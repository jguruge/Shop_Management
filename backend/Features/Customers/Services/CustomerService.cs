using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Customers.DTOs;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Messaging;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Customers.Services;

public class CustomerService(
    AppDbContext db,
    ReceivablesService receivables,
    NumberSequenceService numbers,
    SettingsService settings,
    ISmsSender sms,
    ICurrentUser currentUser)
{
    private static readonly CreditStatus[] Open = [CreditStatus.Unpaid, CreditStatus.PartiallyPaid];

    public async Task<PagedResult<CustomerListItem>> ListAsync(CustomerQuery query, CancellationToken ct)
    {
        var today = ShopClock.Today;
        var q = db.Customers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            // Match phone numbers only when the search is a number (so "CAB-1234" doesn't match every 07x…1234 mobile)
            var digits = query.Search.Any(char.IsLetter) ? "" : new string(query.Search.Where(char.IsDigit).ToArray());
            var vehicle = $"%{NormalizeVehicle(query.Search)}%";
            q = q.Where(c => EF.Functions.ILike(c.Name, s) || EF.Functions.ILike(c.Code, s) ||
                             (digits.Length >= 3 && c.Mobile.Contains(digits)) ||
                             (c.NicOrBrn != null && EF.Functions.ILike(c.NicOrBrn, s)) ||
                             c.Vehicles.Any(v => EF.Functions.ILike(v.VehicleNo, vehicle)));
        }
        if (query.Type is not null) q = q.Where(c => c.Type == query.Type);
        if (query.Status is not null) q = q.Where(c => c.Status == query.Status);
        if (query.WithBalance == true)
            q = q.Where(c => db.CreditSales.Any(cs => cs.CustomerId == c.Id && Open.Contains(cs.Status) && cs.Balance > 0));
        if (query.Overdue == true)
            q = q.Where(c => db.CreditSales.Any(cs => cs.CustomerId == c.Id && Open.Contains(cs.Status) && cs.Balance > 0 && cs.DueDate < today));

        return await q.OrderBy(c => c.Name)
            .Select(c => new CustomerListItem(c.Id, c.Code, c.Name, c.Type, c.Mobile, c.City, c.CreditAllowed, c.CreditLimit,
                db.CreditSales.Where(cs => cs.CustomerId == c.Id && Open.Contains(cs.Status)).Sum(cs => cs.Balance),
                db.CreditSales.Where(cs => cs.CustomerId == c.Id && Open.Contains(cs.Status) && cs.DueDate < today).Sum(cs => cs.Balance),
                c.Status, c.Vehicles.Select(v => v.VehicleNo).ToList()))
            .ToPagedAsync(query, ct);
    }

    public async Task<CustomerDetail> GetAsync(int id, CancellationToken ct)
    {
        var c = await db.Customers.AsNoTracking().Include(x => x.Vehicles).FirstOrDefaultAsync(x => x.Id == id, ct)
                ?? throw new NotFoundException(nameof(Customer), id);
        return new CustomerDetail(c.Id, c.Code, c.Name, c.Type, c.Mobile, c.Phone2, c.NicOrBrn, c.Address, c.City, c.Email,
            c.CreditAllowed, c.CreditLimit, c.CreditPeriodDays, c.PriceLevel, c.GuarantorName, c.GuarantorPhone, c.Notes, c.Status,
            c.Vehicles.Select(v => new CustomerVehicleDto(v.Id, v.VehicleNo, v.Make, v.Model, v.Year)).ToList(),
            await receivables.AccountAsync(id, ct), c.CreatedAt);
    }

    public async Task<CustomerDetail> SaveAsync(int? id, SaveCustomerRequest r, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        var mobile = NormalizeMobile(r.Mobile);
        if (mobile.Length < 9) throw new BusinessRuleException("Enter a valid mobile number.");
        if (await db.Customers.AnyAsync(c => c.Mobile == mobile && c.Id != id, ct))
            throw new ConflictException("Another customer already has this mobile number."); // FR-CU-03

        Customer customer;
        if (id is null)
        {
            customer = new Customer
            {
                Code = await numbers.NextAsync("Customer", app.Numbering.CustomerPrefix, yearly: false, ct: ct),
                Name = r.Name, Mobile = mobile, CreditPeriodDays = app.Credit.DefaultCreditPeriodDays
            };
            db.Customers.Add(customer);
        }
        else
        {
            customer = await db.Customers.Include(c => c.Vehicles).FirstOrDefaultAsync(c => c.Id == id, ct)
                       ?? throw new NotFoundException(nameof(Customer), id);
        }

        customer.Name = r.Name.Trim();
        customer.Type = r.Type;
        customer.Mobile = mobile;
        customer.Phone2 = r.Phone2;
        customer.NicOrBrn = r.NicOrBrn?.Trim().ToUpperInvariant();
        customer.Address = r.Address;
        customer.City = r.City;
        customer.Email = r.Email;
        customer.PriceLevel = r.PriceLevel;
        customer.GuarantorName = r.GuarantorName;
        customer.GuarantorPhone = r.GuarantorPhone;
        customer.Notes = r.Notes;

        // FR-CU-01: only Manager/Admin change credit settings and status
        if (currentUser.IsManagerOrAdmin)
        {
            if (r.CreditAllowed && string.IsNullOrWhiteSpace(customer.NicOrBrn))
                throw new BusinessRuleException("NIC or business registration number is required for credit customers.");
            if (r.CreditLimit < 0) throw new BusinessRuleException("Credit limit cannot be negative.");
            customer.CreditAllowed = r.CreditAllowed;
            customer.CreditLimit = r.CreditAllowed ? r.CreditLimit : 0;
            customer.CreditPeriodDays = r.CreditPeriodDays is > 0 ? r.CreditPeriodDays.Value : customer.CreditPeriodDays;
            customer.Status = r.Status;
        }

        customer.Vehicles.Clear();
        foreach (var v in r.Vehicles.Where(v => !string.IsNullOrWhiteSpace(v.VehicleNo)).DistinctBy(v => NormalizeVehicle(v.VehicleNo)))
            customer.Vehicles.Add(new CustomerVehicle { VehicleNo = NormalizeVehicle(v.VehicleNo), Make = v.Make, Model = v.Model, Year = v.Year });

        await db.SaveChangesAsync(ct);
        return await GetAsync(customer.Id, ct);
    }

    public async Task<IReadOnlyList<PurchaseHistoryItem>> PurchasesAsync(int id, CancellationToken ct) =>
        await db.Sales.AsNoTracking().Where(s => s.CustomerId == id).OrderByDescending(s => s.SaleDate).Take(200)
            .Select(s => new PurchaseHistoryItem(s.Id, s.SaleNo, s.SaleDate, s.VehicleNo, s.Total, s.BalanceAmount, s.Status,
                string.Join(", ", s.Items.Select(i => (i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item") + " × " + i.Quantity + (i.UnitLabel != null ? " " + i.UnitLabel : "")))))
            .ToListAsync(ct);

    public async Task<IReadOnlyList<NoteDto>> NotesAsync(int id, CancellationToken ct) =>
        await db.FollowUpNotes.AsNoTracking().Where(n => n.CustomerId == id).OrderByDescending(n => n.CreatedAt)
            .Select(n => new NoteDto(n.Id, n.Note, n.PromiseDate, n.CreatedAt, db.Users.Where(u => u.Id == n.CreatedById).Select(u => u.FullName).FirstOrDefault()))
            .ToListAsync(ct);

    public async Task<NoteDto> AddNoteAsync(int id, AddNoteRequest r, CancellationToken ct)
    {
        if (!await db.Customers.AnyAsync(c => c.Id == id, ct)) throw new NotFoundException(nameof(Customer), id);
        var note = new FollowUpNote { CustomerId = id, Note = r.Note.Trim(), PromiseDate = r.PromiseDate };
        db.FollowUpNotes.Add(note);
        await db.SaveChangesAsync(ct);
        return (await NotesAsync(id, ct)).First(n => n.Id == note.Id);
    }

    public async Task<IReadOnlyList<ReminderDto>> RemindersAsync(int id, CancellationToken ct) =>
        await db.ReminderLogs.AsNoTracking().Where(r => r.CustomerId == id).OrderByDescending(r => r.CreatedAt)
            .Select(r => new ReminderDto(r.Id, r.Channel, r.Message, r.Status, r.CreatedAt,
                db.Users.Where(u => u.Id == r.CreatedById).Select(u => u.FullName).FirstOrDefault()))
            .ToListAsync(ct);

    public async Task<string> ReminderTextAsync(int id, string language, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException(nameof(Customer), id);
        var account = await receivables.AccountAsync(id, ct);
        var template = language == "si" ? app.Templates.PaymentReminderSi : app.Templates.PaymentReminderEn;
        return template.Replace("{name}", customer.Name).Replace("{shop}", app.Shop.Name)
            .Replace("{balance}", account.Outstanding.ToString("N2"))
            .Replace("{date}", account.OldestUnpaidDate?.ToString("dd MMM yyyy") ?? "-");
    }

    // FR-NT-10/13: SMS is sent through the gateway; WhatsApp/Email are opened by the browser and logged here
    public async Task<ReminderDto> SendReminderAsync(int id, SendReminderRequest r, CancellationToken ct)
    {
        var customer = await db.Customers.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, ct) ?? throw new NotFoundException(nameof(Customer), id);
        var message = string.IsNullOrWhiteSpace(r.Message) ? await ReminderTextAsync(id, r.Language, ct) : r.Message.Trim();
        var status = r.Channel == ReminderChannel.Sms ? await sms.SendAsync(customer.Mobile, message, ct) : "Opened";
        var log = new ReminderLog { CustomerId = id, Channel = r.Channel, Message = message, Status = status };
        db.ReminderLogs.Add(log);
        await db.SaveChangesAsync(ct);
        return (await RemindersAsync(id, ct)).First(x => x.Id == log.Id);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var customer = await db.Customers.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Customer), id);
        if (await db.Sales.AnyAsync(x => x.CustomerId == id, ct) || await db.CreditSales.AnyAsync(x => x.CustomerId == id, ct) ||
            await db.CustomerPayments.AnyAsync(x => x.CustomerId == id, ct))
            throw new BusinessRuleException($"{customer.Name} has sales or payments, so the record must stay. Block the customer instead.", "in_use");
        db.FollowUpNotes.RemoveRange(db.FollowUpNotes.Where(n => n.CustomerId == id));
        db.ReminderLogs.RemoveRange(db.ReminderLogs.Where(r => r.CustomerId == id));
        db.Customers.Remove(customer);
        await SafeDelete.SaveAsync(db, $"{customer.Name} is still linked to other records. Block the customer instead.", ct);
    }

    public async Task<byte[]> StatementPdfAsync(int id, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        var s = await receivables.StatementAsync(id, from, to, ct);
        var rows = new List<IReadOnlyList<string>>
        {
            new[] { from.ToString("dd MMM yyyy"), "Opening balance", "", "", "", "", PdfStyles.Money(s.OpeningBalance) }
        };
        rows.AddRange(s.Lines.Select(l => (IReadOnlyList<string>)new[]
        {
            ShopClock.ToLocal(l.Date).ToString("dd MMM yyyy"), l.Type, l.Reference, l.Description ?? "",
            l.Debit == 0 ? "" : PdfStyles.Money(l.Debit), l.Credit == 0 ? "" : PdfStyles.Money(l.Credit), PdfStyles.Money(l.Balance)
        }));
        return PdfStyles.Report(app.Shop, new PdfReport
        {
            Title = "Customer Statement",
            Subtitle = $"{from:dd MMM yyyy} – {to:dd MMM yyyy}",
            Filters = [("Customer", s.CustomerName), ("Mobile", s.Mobile)],
            Columns = [new("Date"), new("Type"), new("Reference"), new("Details"), new("Debit", true), new("Credit", true), new("Balance", true)],
            Rows = rows,
            TotalRow = ["", "Closing balance (LKR)", "", "", PdfStyles.Money(s.Lines.Sum(l => l.Debit)), PdfStyles.Money(s.Lines.Sum(l => l.Credit)), PdfStyles.Money(s.ClosingBalance)],
            Summary =
            [
                ("Opening balance", $"LKR {PdfStyles.Money(s.OpeningBalance)}"),
                ("Charged", $"LKR {PdfStyles.Money(s.Lines.Sum(l => l.Debit))}"),
                ("Paid", $"LKR {PdfStyles.Money(s.Lines.Sum(l => l.Credit))}"),
                ("Closing balance", $"LKR {PdfStyles.Money(s.ClosingBalance)}")
            ]
        });
    }

    // 0771234567, +94 77 123 4567, 94771234567 → 0771234567
    public static string NormalizeMobile(string mobile)
    {
        var digits = new string(mobile.Where(char.IsDigit).ToArray());
        if (digits.StartsWith("94") && digits.Length == 11) digits = "0" + digits[2..];
        if (digits.Length == 9 && digits[0] == '7') digits = "0" + digits;
        return digits;
    }

    public static string NormalizeVehicle(string vehicleNo) =>
        string.Join('-', vehicleNo.ToUpperInvariant().Split((char[])[' ', '-'], StringSplitOptions.RemoveEmptyEntries));
}
