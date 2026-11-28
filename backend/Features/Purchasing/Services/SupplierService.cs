using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Purchasing.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Time;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Purchasing.Services;

public class SupplierService(AppDbContext db)
{
    private static readonly HashSet<string> DateFormats = ["dd/MM/yyyy", "MM/dd/yyyy", "yyyy-MM-dd", "dd-MM-yyyy", "dd.MM.yyyy"];

    public async Task<IReadOnlyList<SupplierDto>> ListAsync(string? search, CancellationToken ct)
    {
        var q = db.Suppliers.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim()}%";
            q = q.Where(x => EF.Functions.ILike(x.Name, s) || (x.Phone != null && EF.Functions.ILike(x.Phone, s)));
        }
        var suppliers = await q.OrderBy(x => x.Name).ToListAsync(ct);
        var totals = await TotalsAsync(suppliers.Select(s => s.Id).ToList(), ct);
        return suppliers.Select(s => ToDto(s, totals.GetValueOrDefault(s.Id))).ToList();
    }

    public async Task<SupplierDto> GetAsync(int id, CancellationToken ct)
    {
        var s = await db.Suppliers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException(nameof(Supplier), id);
        return ToDto(s, (await TotalsAsync([id], ct)).GetValueOrDefault(id));
    }

    public async Task<SupplierDto> SaveAsync(int? id, SaveSupplierRequest r, CancellationToken ct)
    {
        var format = string.IsNullOrWhiteSpace(r.InvoiceDateFormat) ? "dd/MM/yyyy" : r.InvoiceDateFormat;
        if (!DateFormats.Contains(format)) throw new BusinessRuleException($"Date format must be one of: {string.Join(", ", DateFormats)}.");

        var s = id is null
            ? db.Suppliers.Add(new Supplier { Name = r.Name }).Entity
            : await db.Suppliers.FindAsync([id.Value], ct) ?? throw new NotFoundException(nameof(Supplier), id);
        s.Name = r.Name.Trim();
        s.ContactPerson = r.ContactPerson;
        s.Phone = r.Phone;
        s.Phone2 = r.Phone2;
        s.Email = r.Email;
        s.Address = r.Address;
        s.VatNo = r.VatNo;
        s.PaymentTermsDays = Math.Max(0, r.PaymentTermsDays);
        s.BankDetails = r.BankDetails;
        s.OurCustomerCode = r.OurCustomerCode;
        s.InvoiceDateFormat = format;
        s.ChequePayeeName = r.ChequePayeeName;
        s.Notes = r.Notes;
        s.IsActive = r.IsActive;
        await db.SaveChangesAsync(ct);
        return await GetAsync(s.Id, ct);
    }

    public async Task<IReadOnlyList<SupplierPaymentDto>> PaymentsAsync(int supplierId, CancellationToken ct) =>
        await db.SupplierPayments.AsNoTracking().Where(p => p.SupplierId == supplierId)
            .OrderByDescending(p => p.PaymentDate).ThenByDescending(p => p.Id)
            .Select(p => new SupplierPaymentDto(p.Id, p.PaymentDate, p.Amount, p.Method, p.ChequeNo, p.ChequeDate, p.Reference, p.Note))
            .ToListAsync(ct);

    // FR-INV-03: allocated to the oldest unpaid posted invoices first
    public async Task<SupplierDto> RecordPaymentAsync(int supplierId, SupplierPaymentRequest r, CancellationToken ct)
    {
        if (!await db.Suppliers.AnyAsync(s => s.Id == supplierId, ct)) throw new NotFoundException(nameof(Supplier), supplierId);
        if (r.Method == PaymentMethod.Cheque && string.IsNullOrWhiteSpace(r.ChequeNo))
            throw new BusinessRuleException("Cheque number is required.");

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        db.SupplierPayments.Add(new SupplierPayment
        {
            SupplierId = supplierId, Amount = r.Amount, Method = r.Method, PaymentDate = r.PaymentDate ?? ShopClock.Today,
            ChequeNo = r.ChequeNo, ChequeDate = r.ChequeDate, Reference = r.Reference, Note = r.Note
        });

        var remaining = r.Amount;
        var invoices = await db.PurchaseInvoices
            .Where(i => i.SupplierId == supplierId && i.Status == PurchaseInvoiceStatus.Posted && i.PaidAmount < i.GrandTotal)
            .OrderBy(i => i.DueDate ?? i.InvoiceDate).ThenBy(i => i.Id).ToListAsync(ct);
        foreach (var invoice in invoices)
        {
            if (remaining <= 0) break;
            var pay = Math.Min(remaining, invoice.GrandTotal - invoice.PaidAmount);
            invoice.PaidAmount += pay;
            remaining -= pay;
        }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(supplierId, ct);
    }

    private async Task<Dictionary<int, (decimal Purchased, decimal Paid, DateOnly? Last)>> TotalsAsync(List<int> ids, CancellationToken ct)
    {
        var invoices = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => ids.Contains(i.SupplierId) && i.Status == PurchaseInvoiceStatus.Posted)
            .GroupBy(i => i.SupplierId)
            .Select(g => new { g.Key, Total = g.Sum(i => i.GrandTotal), Last = g.Max(i => (DateOnly?)i.InvoiceDate) })
            .ToListAsync(ct);
        var payments = await db.SupplierPayments.AsNoTracking().Where(p => ids.Contains(p.SupplierId))
            .GroupBy(p => p.SupplierId).Select(g => new { g.Key, Paid = g.Sum(p => p.Amount) }).ToListAsync(ct);
        // Cash invoices are paid on the spot
        var cashPaid = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => ids.Contains(i.SupplierId) && i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Cash)
            .GroupBy(i => i.SupplierId).Select(g => new { g.Key, Paid = g.Sum(i => i.GrandTotal) }).ToListAsync(ct);

        return ids.ToDictionary(id => id, id =>
        {
            var inv = invoices.FirstOrDefault(i => i.Key == id);
            var paid = (payments.FirstOrDefault(p => p.Key == id)?.Paid ?? 0) + (cashPaid.FirstOrDefault(p => p.Key == id)?.Paid ?? 0);
            return (inv?.Total ?? 0, paid, inv?.Last);
        });
    }

    private static SupplierDto ToDto(Supplier s, (decimal Purchased, decimal Paid, DateOnly? Last) t) =>
        new(s.Id, s.Name, s.ContactPerson, s.Phone, s.Phone2, s.Email, s.Address, s.VatNo, s.PaymentTermsDays, s.BankDetails,
            s.OurCustomerCode, s.InvoiceDateFormat, s.ChequePayeeName, s.Notes, s.IsActive, t.Purchased, t.Purchased - t.Paid, t.Last);

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var supplier = await db.Suppliers.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Supplier), id);
        if (await db.PurchaseInvoices.AnyAsync(i => i.SupplierId == id, ct) || await db.SupplierPayments.AnyAsync(p => p.SupplierId == id, ct))
            throw new BusinessRuleException($"{supplier.Name} has purchase invoices or payments, so it can't be deleted.", "in_use");
        var products = await db.Products.CountAsync(p => p.SupplierId == id, ct);
        if (products > 0) throw new BusinessRuleException($"{products} product(s) are bought from {supplier.Name}. Change their supplier first.", "in_use");
        db.SupplierItemMappings.RemoveRange(db.SupplierItemMappings.Where(m => m.SupplierId == id));
        db.Suppliers.Remove(supplier);
        await SafeDelete.SaveAsync(db, $"{supplier.Name} is still in use.", ct);
    }
}
