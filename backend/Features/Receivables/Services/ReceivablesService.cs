using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Customers.DTOs;
using ShopManagement.Api.Features.Receivables.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Receivables.Services;

public class ReceivablesService(AppDbContext db, NumberSequenceService numbers, SettingsService settings, ICurrentUser currentUser)
{
    private static readonly CreditStatus[] Open = [CreditStatus.Unpaid, CreditStatus.PartiallyPaid];

    // ---------- Credit creation (called by SalesService inside its transaction) ----------

    public async Task<CreditSale> CreateCreditAsync(Sale sale, Customer customer, decimal amount, CancellationToken ct)
    {
        var credit = new CreditSale
        {
            Sale = sale,
            CustomerId = customer.Id,
            CreditAmount = amount,
            Balance = amount,
            DueDate = ShopClock.LocalDate(sale.SaleDate).AddDays(customer.CreditPeriodDays > 0 ? customer.CreditPeriodDays
                : (await settings.GetAsync(ct)).Credit.DefaultCreditPeriodDays)
        };
        db.CreditSales.Add(credit);

        // FR-CR-12: an existing advance is used automatically
        var advances = await db.CustomerPayments
            .Where(p => p.CustomerId == customer.Id && p.Status == RecordStatus.Active && p.UnallocatedAmount > 0)
            .OrderBy(p => p.PaymentDate).ToListAsync(ct);
        foreach (var payment in advances)
        {
            if (credit.Balance <= 0) break;
            var take = Math.Min(payment.UnallocatedAmount, credit.Balance);
            Allocate(payment, credit, take);
        }
        return credit;
    }

    // FR-CR-30/31 and FR-SL-12
    public async Task<CreditCheck> CheckCreditAsync(int customerId, decimal additional, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, ct)
                       ?? throw new NotFoundException(nameof(Customer), customerId);
        var app = await settings.GetAsync(ct);
        var today = ShopClock.Today;
        var open = await db.CreditSales.AsNoTracking().Where(c => c.CustomerId == customerId && Open.Contains(c.Status))
            .Select(c => new { c.Balance, c.DueDate }).ToListAsync(ct);
        var advance = await db.CustomerPayments.Where(p => p.CustomerId == customerId && p.Status == RecordStatus.Active)
            .SumAsync(p => p.UnallocatedAmount, ct);

        var outstanding = open.Sum(c => c.Balance);
        var overdueRows = open.Where(c => c.DueDate < today).ToList();
        var maxDays = overdueRows.Count == 0 ? 0 : overdueRows.Max(c => today.DayNumber - c.DueDate.DayNumber);
        var available = customer.CreditLimit - outstanding + advance;

        string? reason = null;
        if (customer.Status == CustomerStatus.Blocked) reason = "This customer is blocked.";
        else if (app.Credit.BlockWhenOverLimit && customer.CreditLimit > 0 && additional > 0 && outstanding + additional - advance > customer.CreditLimit)
            reason = $"Credit limit LKR {customer.CreditLimit:N2} would be exceeded (outstanding LKR {outstanding:N2}).";
        else if (maxDays > app.Credit.BlockWhenOverdueDays)
            reason = $"Customer has a balance overdue by {maxDays} days.";

        return new CreditCheck(customer.CreditAllowed, customer.CreditLimit, outstanding, overdueRows.Sum(c => c.Balance), maxDays,
            advance, available, reason is not null, reason);
    }

    // ---------- Payments ----------

    public async Task<PaymentDto> RecordPaymentAsync(int customerId, PaymentRequest r, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == customerId, ct)) throw new NotFoundException(nameof(Customer), customerId);
        if (r.Method == PaymentMethod.Cheque && string.IsNullOrWhiteSpace(r.ChequeNo)) throw new BusinessRuleException("Cheque number is required.");

        var app = await settings.GetAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = new CustomerPayment
        {
            ReceiptNo = await numbers.NextAsync("Receipt", app.Numbering.ReceiptPrefix, ct: ct),
            CustomerId = customerId,
            Amount = r.Amount,
            UnallocatedAmount = r.Amount,
            Method = r.Method,
            Reference = r.Reference,
            ChequeNo = r.ChequeNo,
            ChequeDate = r.ChequeDate
        };
        db.CustomerPayments.Add(payment);

        var credits = await db.CreditSales.Include(c => c.Sale)
            .Where(c => c.CustomerId == customerId && Open.Contains(c.Status))
            .OrderBy(c => c.DueDate).ThenBy(c => c.Id).ToListAsync(ct);

        if (r.Allocations.Count > 0)
        {
            if (r.Allocations.Sum(a => a.Amount) > r.Amount) throw new BusinessRuleException("Allocated amounts exceed the payment.");
            foreach (var a in r.Allocations)
            {
                var credit = credits.FirstOrDefault(c => c.Id == a.CreditSaleId)
                             ?? throw new BusinessRuleException("A selected invoice is not open for this customer.");
                if (a.Amount > credit.Balance) throw new BusinessRuleException($"{credit.Sale.SaleNo}: amount is more than its balance LKR {credit.Balance:N2}.");
                Allocate(payment, credit, a.Amount);
            }
        }
        else
        {
            foreach (var credit in credits)
            {
                if (payment.UnallocatedAmount <= 0) break;
                Allocate(payment, credit, Math.Min(payment.UnallocatedAmount, credit.Balance));
            }
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetPaymentAsync(payment.Id, ct);
    }

    private void Allocate(CustomerPayment payment, CreditSale credit, decimal amount)
    {
        if (amount <= 0) return;
        payment.UnallocatedAmount -= amount;
        payment.Allocations.Add(new PaymentAllocation { CreditSale = credit, Amount = amount });
        credit.PaidAmount += amount;
        Recalculate(credit);
        credit.Sale.PaidAmount += amount;
        credit.Sale.BalanceAmount = credit.Balance;
    }

    public static void Recalculate(CreditSale credit)
    {
        credit.Balance = credit.CreditAmount - credit.PaidAmount - credit.ReturnCredit - credit.WrittenOffAmount;
        if (credit.Status == CreditStatus.WrittenOff) return;
        credit.Status = credit.Balance <= 0 ? CreditStatus.Paid : credit.PaidAmount + credit.ReturnCredit > 0 ? CreditStatus.PartiallyPaid : CreditStatus.Unpaid;
    }

    // FR-CR-14: e.g. bounced cheque
    public async Task<PaymentDto> ReversePaymentAsync(int paymentId, string reason, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var payment = await db.CustomerPayments.Include(p => p.Allocations).ThenInclude(a => a.CreditSale).ThenInclude(c => c.Sale)
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct) ?? throw new NotFoundException("Payment", paymentId);
        if (payment.Status == RecordStatus.Reversed) throw new BusinessRuleException("This payment is already reversed.");

        foreach (var a in payment.Allocations)
        {
            var credit = a.CreditSale;
            if (credit.Status == CreditStatus.WrittenOff) throw new BusinessRuleException($"{credit.Sale.SaleNo} was written off; it cannot be re-opened.");
            credit.PaidAmount -= a.Amount;
            Recalculate(credit);
            credit.Sale.PaidAmount -= a.Amount;
            credit.Sale.BalanceAmount = credit.Balance;
        }
        payment.Status = RecordStatus.Reversed;
        payment.ReverseReason = reason;
        payment.UnallocatedAmount = 0;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetPaymentAsync(paymentId, ct);
    }

    public async Task<PaymentDto> GetPaymentAsync(int id, CancellationToken ct)
    {
        var p = await db.CustomerPayments.AsNoTracking().Include(x => x.Customer)
            .Include(x => x.Allocations).ThenInclude(a => a.CreditSale).ThenInclude(c => c.Sale)
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Payment", id);
        var receivedBy = await db.Users.Where(u => u.Id == p.CreatedById).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        var balance = await OutstandingAsync(p.CustomerId, ct);
        return new PaymentDto(p.Id, p.ReceiptNo, p.CustomerId, p.Customer.Name, p.PaymentDate, p.Amount, p.UnallocatedAmount, p.Method,
            p.Reference, p.ChequeNo, p.ChequeDate, p.Status, p.ReverseReason, receivedBy,
            p.Allocations.Select(a => new AllocationDto(a.CreditSaleId, a.CreditSale.Sale.SaleNo, a.Amount)).ToList(), balance);
    }

    public async Task<IReadOnlyList<PaymentDto>> PaymentsAsync(int customerId, CancellationToken ct)
    {
        var ids = await db.CustomerPayments.Where(p => p.CustomerId == customerId).OrderByDescending(p => p.PaymentDate)
            .Select(p => p.Id).Take(200).ToListAsync(ct);
        var result = new List<PaymentDto>();
        foreach (var id in ids) result.Add(await GetPaymentAsync(id, ct));
        return result;
    }

    // ---------- Credit sale management ----------

    public async Task<PagedResult<CreditSaleDto>> ListAsync(CreditQuery query, CancellationToken ct)
    {
        var today = ShopClock.Today;
        var q = db.CreditSales.AsNoTracking();
        if (query.CustomerId is not null) q = q.Where(c => c.CustomerId == query.CustomerId);
        if (query.SellerId is not null) q = q.Where(c => c.Sale.SellerId == query.SellerId);
        q = query.Status switch
        {
            "Open" => q.Where(c => Open.Contains(c.Status)),
            "Overdue" => q.Where(c => Open.Contains(c.Status) && c.DueDate < today),
            "Unpaid" => q.Where(c => c.Status == CreditStatus.Unpaid),
            "PartiallyPaid" => q.Where(c => c.Status == CreditStatus.PartiallyPaid),
            "Paid" => q.Where(c => c.Status == CreditStatus.Paid),
            "WrittenOff" => q.Where(c => c.Status == CreditStatus.WrittenOff),
            _ => q
        };
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(c => EF.Functions.ILike(c.Customer.Name, s) || EF.Functions.ILike(c.Sale.SaleNo, s) || EF.Functions.ILike(c.Customer.Mobile, s));
        }

        return await q.OrderBy(c => Open.Contains(c.Status) ? 0 : 1).ThenBy(c => c.DueDate)
            .Select(c => new CreditSaleDto(c.Id, c.SaleId, c.Sale.SaleNo, c.Sale.SaleDate, c.CustomerId, c.Customer.Name, c.Customer.Mobile,
                c.CreditAmount, c.PaidAmount, c.ReturnCredit, c.WrittenOffAmount, c.Balance, c.DueDate,
                Open.Contains(c.Status) && c.DueDate < today ? "Overdue" : c.Status.ToString(),
                Open.Contains(c.Status) && c.DueDate < today ? today.DayNumber - c.DueDate.DayNumber : 0,
                c.PromiseToPayDate, c.Sale.Seller.FullName,
                string.Join(", ", c.Sale.Items.Select(i => i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item"))))
            .ToPagedAsync(query, ct);
    }

    public async Task WriteOffAsync(int creditSaleId, string reason, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) throw new ForbiddenException("Only an Admin can write off bad debt.");
        var credit = await db.CreditSales.Include(c => c.Sale).FirstOrDefaultAsync(c => c.Id == creditSaleId, ct)
                     ?? throw new NotFoundException("Credit sale", creditSaleId);
        if (!Open.Contains(credit.Status)) throw new BusinessRuleException("Only unpaid credit can be written off.");
        credit.WrittenOffAmount = credit.Balance;
        credit.Status = CreditStatus.WrittenOff;
        credit.WriteOffReason = reason;
        Recalculate(credit);
        credit.Sale.BalanceAmount = 0;
        await db.SaveChangesAsync(ct);
    }

    public async Task SetPromiseAsync(int creditSaleId, DateOnly? date, CancellationToken ct)
    {
        var credit = await db.CreditSales.FindAsync([creditSaleId], ct) ?? throw new NotFoundException("Credit sale", creditSaleId);
        credit.PromiseToPayDate = date;
        await db.SaveChangesAsync(ct);
    }

    // ---------- Summaries ----------

    public async Task<decimal> OutstandingAsync(int customerId, CancellationToken ct) =>
        await db.CreditSales.Where(c => c.CustomerId == customerId && Open.Contains(c.Status)).SumAsync(c => c.Balance, ct);

    public async Task<AccountSummary> AccountAsync(int customerId, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, ct) ?? throw new NotFoundException(nameof(Customer), customerId);
        var today = ShopClock.Today;
        var open = await db.CreditSales.AsNoTracking().Where(c => c.CustomerId == customerId && Open.Contains(c.Status))
            .Select(c => new { c.Balance, c.DueDate, c.Sale.SaleDate }).ToListAsync(ct);
        var purchases = await db.Sales.Where(s => s.CustomerId == customerId && s.Status != SaleStatus.Voided)
            .SumAsync(s => s.Total - s.ReturnedAmount, ct);
        var paidAtSale = await db.Sales.Where(s => s.CustomerId == customerId && s.Status != SaleStatus.Voided)
            .SumAsync(s => s.Payments.Sum(p => p.Amount), ct);
        var payments = await db.CustomerPayments.Where(p => p.CustomerId == customerId && p.Status == RecordStatus.Active)
            .Select(p => new { p.Amount, p.UnallocatedAmount, p.PaymentDate }).ToListAsync(ct);

        var outstanding = open.Sum(c => c.Balance);
        var overdue = open.Where(c => c.DueDate < today).ToList();
        var advance = payments.Sum(p => p.UnallocatedAmount);
        return new AccountSummary(purchases, paidAtSale + payments.Sum(p => p.Amount), outstanding, overdue.Sum(c => c.Balance), advance,
            customer.CreditLimit, customer.CreditLimit - outstanding + advance,
            open.Count == 0 ? null : ShopClock.LocalDate(open.Min(c => c.SaleDate)),
            overdue.Count == 0 ? 0 : overdue.Max(c => today.DayNumber - c.DueDate.DayNumber),
            payments.Count == 0 ? null : payments.Max(p => p.PaymentDate), open.Count);
    }

    // FR-CR-21: buckets by days past due date
    public async Task<AgingReport> AgingAsync(int? sellerId, CancellationToken ct)
    {
        var today = ShopClock.Today;
        var q = db.CreditSales.AsNoTracking().Where(c => Open.Contains(c.Status) && c.Balance > 0);
        if (sellerId is not null) q = q.Where(c => c.Sale.SellerId == sellerId);
        var rows = await q.Select(c => new { c.CustomerId, c.Customer.Name, c.Customer.Mobile, c.Balance, c.DueDate }).ToListAsync(ct);

        var result = rows.GroupBy(r => new { r.CustomerId, r.Name, r.Mobile }).Select(g =>
        {
            decimal Bucket(int from, int to) => g.Where(r => { var d = today.DayNumber - r.DueDate.DayNumber; return d >= from && d <= to; }).Sum(r => r.Balance);
            return new AgingRow(g.Key.CustomerId, g.Key.Name, g.Key.Mobile, Bucket(int.MinValue, 0), Bucket(1, 7), Bucket(8, 30),
                Bucket(31, 60), Bucket(61, 90), Bucket(91, int.MaxValue), g.Sum(r => r.Balance));
        }).OrderByDescending(r => r.Total - r.Current).ThenByDescending(r => r.Total).ToList();

        var totals = new AgingRow(0, "Total", "", result.Sum(r => r.Current), result.Sum(r => r.Days1To7), result.Sum(r => r.Days8To30),
            result.Sum(r => r.Days31To60), result.Sum(r => r.Days61To90), result.Sum(r => r.Over90), result.Sum(r => r.Total));
        return new AgingReport(result, totals);
    }

    // FR-CR-22
    public async Task<IReadOnlyList<CollectionItem>> CollectionListAsync(bool overdueOnly, int? sellerId, CancellationToken ct)
    {
        var today = ShopClock.Today;
        var q = db.CreditSales.AsNoTracking().Where(c => Open.Contains(c.Status) && c.Balance > 0);
        if (sellerId is not null) q = q.Where(c => c.Sale.SellerId == sellerId);
        var credits = await q.Select(c => new { c.CustomerId, c.Customer.Name, c.Customer.Mobile, c.Customer.Type, c.Balance, c.DueDate, c.Sale.SaleDate, c.PromiseToPayDate })
            .ToListAsync(ct);
        var ids = credits.Select(c => c.CustomerId).Distinct().ToList();
        var lastPayments = await db.CustomerPayments.AsNoTracking().Where(p => ids.Contains(p.CustomerId) && p.Status == RecordStatus.Active)
            .GroupBy(p => p.CustomerId).Select(g => new { g.Key, Last = g.Max(p => p.PaymentDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        var notes = await db.FollowUpNotes.AsNoTracking().Where(n => ids.Contains(n.CustomerId))
            .OrderByDescending(n => n.CreatedAt).Select(n => new { n.CustomerId, n.Note, n.PromiseDate }).ToListAsync(ct);

        return credits.GroupBy(c => new { c.CustomerId, c.Name, c.Mobile, c.Type })
            .Select(g =>
            {
                var overdue = g.Where(c => c.DueDate < today).ToList();
                var note = notes.FirstOrDefault(n => n.CustomerId == g.Key.CustomerId);
                var promise = new[] { note?.PromiseDate }.Concat(g.Select(c => c.PromiseToPayDate)).Where(d => d >= today).Min();
                return new CollectionItem(g.Key.CustomerId, g.Key.Name, g.Key.Mobile, g.Key.Type, g.Sum(c => c.Balance), overdue.Sum(c => c.Balance),
                    ShopClock.LocalDate(g.Min(c => c.SaleDate)), overdue.Count == 0 ? 0 : overdue.Max(c => today.DayNumber - c.DueDate.DayNumber),
                    lastPayments.TryGetValue(g.Key.CustomerId, out var lp) ? lp : null, promise, note?.Note, g.Count());
            })
            .Where(c => !overdueOnly || c.Overdue > 0)
            .OrderByDescending(c => c.DaysOverdue).ThenByDescending(c => c.Outstanding)
            .ToList();
    }

    // FR-CR-20: opening balance, account activity, closing balance
    public async Task<Statement> StatementAsync(int customerId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == customerId, ct) ?? throw new NotFoundException(nameof(Customer), customerId);
        var start = ShopClock.StartOfDayUtc(from);
        var end = ShopClock.StartOfDayUtc(to.AddDays(1));

        var entries = new List<(DateTime Date, string Type, string Ref, string? Desc, decimal Debit, decimal Credit)>();
        var credits = await db.CreditSales.AsNoTracking().Where(c => c.CustomerId == customerId)
            .Select(c => new { c.Sale.SaleDate, c.Sale.SaleNo, c.CreditAmount, c.WrittenOffAmount, c.UpdatedAt, c.Status,
                Items = string.Join(", ", c.Sale.Items.Select(i => i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item")) }).ToListAsync(ct);
        entries.AddRange(credits.Select(c => (c.SaleDate, "Credit sale", c.SaleNo, (string?)c.Items, c.CreditAmount, 0m)));
        entries.AddRange(credits.Where(c => c.WrittenOffAmount > 0)
            .Select(c => (c.UpdatedAt ?? c.SaleDate, "Written off", c.SaleNo, (string?)null, 0m, c.WrittenOffAmount)));

        var payments = await db.CustomerPayments.AsNoTracking().Where(p => p.CustomerId == customerId && p.Status == RecordStatus.Active)
            .Select(p => new { p.PaymentDate, p.ReceiptNo, p.Method, p.Amount }).ToListAsync(ct);
        entries.AddRange(payments.Select(p => (p.PaymentDate, "Payment", p.ReceiptNo, (string?)p.Method.ToString(), 0m, p.Amount)));

        var returns = await db.SalesReturns.AsNoTracking().Where(r => r.Sale.CustomerId == customerId && r.CreditedToAccount > 0)
            .Select(r => new { r.ReturnDate, r.ReturnNo, r.Sale.SaleNo, r.CreditedToAccount }).ToListAsync(ct);
        entries.AddRange(returns.Select(r => (r.ReturnDate, "Return", r.ReturnNo, (string?)$"Against {r.SaleNo}", 0m, r.CreditedToAccount)));

        var opening = entries.Where(e => e.Date < start).Sum(e => e.Debit - e.Credit);
        var running = opening;
        var lines = new List<StatementLine>();
        foreach (var e in entries.Where(e => e.Date >= start && e.Date < end).OrderBy(e => e.Date))
        {
            running += e.Debit - e.Credit;
            lines.Add(new StatementLine(e.Date, e.Type, e.Ref, e.Desc, e.Debit, e.Credit, running));
        }
        return new Statement(customer.Id, customer.Name, customer.Mobile, from, to, opening, lines, running);
    }
}
