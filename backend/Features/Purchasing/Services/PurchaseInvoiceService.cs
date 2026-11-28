using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Purchasing.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Settings;

namespace ShopManagement.Api.Features.Purchasing.Services;

public class PurchaseInvoiceService(AppDbContext db, StockService stock, SettingsService settings, ICurrentUser currentUser)
{
    // FR-OCR-16: ± LKR 1.00 tolerance on line and total checks
    public const decimal Tolerance = 1.00m;

    public async Task<PagedResult<PurchaseInvoiceListItem>> ListAsync(PurchaseInvoiceQuery query, CancellationToken ct)
    {
        var q = db.PurchaseInvoices.AsNoTracking();
        if (query.SupplierId is not null) q = q.Where(i => i.SupplierId == query.SupplierId);
        if (query.Status is not null) q = q.Where(i => i.Status == query.Status);
        if (query.Unpaid == true) q = q.Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Credit && i.PaidAmount < i.GrandTotal);
        if (query.From is not null) q = q.Where(i => i.InvoiceDate >= query.From);
        if (query.To is not null) q = q.Where(i => i.InvoiceDate <= query.To);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(i => EF.Functions.ILike(i.SupplierInvoiceNo, s) || EF.Functions.ILike(i.Supplier.Name, s));
        }
        return await q.OrderByDescending(i => i.InvoiceDate).ThenByDescending(i => i.Id)
            .Select(i => new PurchaseInvoiceListItem(i.Id, i.Supplier.Name, i.SupplierId, i.SupplierInvoiceNo, i.InvoiceDate, i.DueDate,
                i.GrandTotal, i.PaymentType == PurchasePaymentType.Cash && i.Status == PurchaseInvoiceStatus.Posted ? i.GrandTotal : i.PaidAmount,
                i.Status != PurchaseInvoiceStatus.Posted || i.PaymentType == PurchasePaymentType.Cash ? 0 : i.GrandTotal - i.PaidAmount,
                i.Status, i.Source, i.PaymentType, i.Lines.Count))
            .ToPagedAsync(query, ct);
    }

    public async Task<PurchaseInvoiceDetail> GetAsync(int id, CancellationToken ct)
    {
        var i = await db.PurchaseInvoices.AsNoTracking()
            .Include(x => x.Supplier).Include(x => x.Documents)
            .Include(x => x.Lines).ThenInclude(l => l.Product).ThenInclude(p => p!.Unit)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Purchase invoice", id);

        var lines = i.Lines.OrderBy(l => l.LineNo).Select(l => new PurchaseLineDto(l.Id, l.LineNo, l.ProductId, l.Product?.Name,
            l.Product?.Sku, l.Product?.Unit?.Symbol, l.SupplierItemCode, l.SupplierDescription, l.PackQty, l.PackUnitCode, l.Litres,
            l.UnitFactor, l.StockQty, l.RatePerPack, l.Discount, l.LineTotal,
            l.StockQty == 0 ? 0 : Math.Round(l.LineTotal / l.StockQty, 2))).ToList();

        var paid = i.PaymentType == PurchasePaymentType.Cash && i.Status == PurchaseInvoiceStatus.Posted ? i.GrandTotal : i.PaidAmount;
        return new PurchaseInvoiceDetail(i.Id, i.SupplierId, i.Supplier.Name, i.SupplierInvoiceNo, i.InvoiceDate, i.SupplyDate, i.DueDate,
            i.SupplierOrderNo, i.PlaceOfSupply, i.DeliveryMode, i.PaymentType, i.Subtotal, i.TotalLitres, i.Discount, i.Tax, i.OtherCharges,
            i.GrandTotal, i.PrintedGrandTotal, paid, i.Status == PurchaseInvoiceStatus.Posted ? i.GrandTotal - paid : 0, i.Status, i.Source,
            i.PostedAt, i.Notes, lines,
            i.Documents.OrderBy(d => d.Id).Select(d => new DocumentDto(d.Id, d.FileName, d.ContentType, d.OcrStatus, d.OcrError, d.CreatedAt)).ToList(),
            Warnings(i));
    }

    public async Task<PurchaseInvoiceDetail> SaveDraftAsync(int? id, SavePurchaseInvoiceRequest r, CancellationToken ct)
    {
        var supplier = await db.Suppliers.FindAsync([r.SupplierId], ct) ?? throw new BusinessRuleException("Supplier not found.");
        if (r.Lines.Count == 0) throw new BusinessRuleException("Add at least one line.");
        if (r.InvoiceDate == default) throw new BusinessRuleException("Invoice date is required.");

        var invoice = id is null
            ? db.PurchaseInvoices.Add(new PurchaseInvoice { SupplierInvoiceNo = r.SupplierInvoiceNo }).Entity
            : await db.PurchaseInvoices.Include(x => x.Lines).FirstOrDefaultAsync(x => x.Id == id, ct)
              ?? throw new NotFoundException("Purchase invoice", id);
        if (invoice.Status != PurchaseInvoiceStatus.Draft) throw new BusinessRuleException("Posted invoices cannot be edited."); // FR-INV-15

        var invoiceNo = r.SupplierInvoiceNo.Trim();
        if (await db.PurchaseInvoices.AnyAsync(x => x.Id != invoice.Id && x.SupplierId == r.SupplierId && x.SupplierInvoiceNo == invoiceNo, ct))
            throw new ConflictException($"Invoice {invoiceNo} from {supplier.Name} is already in the system."); // FR-INV-11

        invoice.SupplierId = r.SupplierId;
        invoice.SupplierInvoiceNo = invoiceNo;
        invoice.InvoiceDate = r.InvoiceDate;
        invoice.SupplyDate = r.SupplyDate ?? r.InvoiceDate;
        invoice.DueDate = r.DueDate ?? (r.PaymentType == PurchasePaymentType.Credit ? r.InvoiceDate.AddDays(supplier.PaymentTermsDays) : r.InvoiceDate);
        invoice.SupplierOrderNo = r.SupplierOrderNo;
        invoice.PlaceOfSupply = r.PlaceOfSupply;
        invoice.DeliveryMode = r.DeliveryMode;
        invoice.PaymentType = r.PaymentType;
        invoice.Discount = r.Discount;
        invoice.Tax = r.Tax;
        invoice.OtherCharges = r.OtherCharges;
        invoice.PrintedGrandTotal = r.PrintedGrandTotal;
        invoice.Notes = r.Notes;
        invoice.Source = r.Source;

        var productIds = r.Lines.Where(l => l.ProductId != null).Select(l => l.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Include(p => p.Unit).Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        if (products.Count != productIds.Count) throw new BusinessRuleException("One or more products were not found.");

        invoice.Lines.Clear();
        var lineNo = 0;
        foreach (var l in r.Lines)
        {
            if (l.PackQty <= 0) throw new BusinessRuleException($"Line {lineNo + 1}: quantity must be greater than zero.");
            if (l.RatePerPack < 0) throw new BusinessRuleException($"Line {lineNo + 1}: rate cannot be negative.");
            var product = l.ProductId is null ? null : products[l.ProductId.Value];
            var factor = await ResolveUnitFactorAsync(r.SupplierId, l, product, ct);
            var lineTotal = Math.Round(l.PackQty * l.RatePerPack - l.Discount, 2);
            // Keep the printed amount when it is within tolerance (e.g. 291,000.01 rate vs 291,000.00 total)
            if (l.PrintedLineTotal is not null && Math.Abs(l.PrintedLineTotal.Value - lineTotal) <= Tolerance) lineTotal = l.PrintedLineTotal.Value;

            invoice.Lines.Add(new PurchaseInvoiceLine
            {
                LineNo = ++lineNo,
                ProductId = l.ProductId,
                SupplierItemCode = l.SupplierItemCode?.Trim(),
                SupplierDescription = l.SupplierDescription?.Trim(),
                PackQty = l.PackQty,
                PackUnitCode = l.PackUnitCode?.Trim().ToUpperInvariant(),
                Litres = l.Litres,
                UnitFactor = factor,
                StockQty = Math.Round(l.PackQty * factor, 3),
                RatePerPack = l.RatePerPack,
                Discount = l.Discount,
                LineTotal = lineTotal
            });
        }

        invoice.Subtotal = invoice.Lines.Sum(l => l.LineTotal);
        invoice.TotalLitres = invoice.Lines.Any(l => l.Litres != null) ? invoice.Lines.Sum(l => l.Litres ?? 0) : null;
        invoice.GrandTotal = invoice.Subtotal - invoice.Discount + invoice.Tax + invoice.OtherCharges;
        if (invoice.PrintedGrandTotal is not null && Math.Abs(invoice.PrintedGrandTotal.Value - invoice.GrandTotal) <= Tolerance)
            invoice.GrandTotal = invoice.PrintedGrandTotal.Value;

        await db.SaveChangesAsync(ct);

        if (r.DocumentIds.Count > 0)
            await db.InvoiceDocuments.Where(d => r.DocumentIds.Contains(d.Id) && (d.PurchaseInvoiceId == null || d.PurchaseInvoiceId == invoice.Id))
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.PurchaseInvoiceId, invoice.Id), ct);

        return await GetAsync(invoice.Id, ct);
    }

    // FR-OCR-41: sell units per pack — explicit, litres per pack for litre products, remembered mapping, or product's purchase unit
    private async Task<decimal> ResolveUnitFactorAsync(int supplierId, PurchaseLineInput l, Product? product, CancellationToken ct)
    {
        if (l.UnitFactor is > 0) return l.UnitFactor.Value;
        if (product is null) return 1;
        if (product.Unit?.Symbol == "L" && l.Litres is > 0) return Math.Round(l.Litres.Value / l.PackQty, 3);
        var mapping = await FindMappingAsync(supplierId, l.SupplierItemCode, l.SupplierDescription, ct);
        if (mapping?.ProductId == product.Id) return mapping.UnitFactor;
        return product.PurchaseUnitFactor is > 0 ? product.PurchaseUnitFactor.Value : 1;
    }

    public async Task<SupplierItemMapping?> FindMappingAsync(int supplierId, string? itemCode, string? description, CancellationToken ct)
    {
        if (!string.IsNullOrWhiteSpace(itemCode))
        {
            var code = itemCode.Trim();
            var byCode = await db.SupplierItemMappings.AsNoTracking()
                .Where(m => m.SupplierId == supplierId && m.SupplierItemCode == code).OrderByDescending(m => m.Id).FirstOrDefaultAsync(ct);
            if (byCode is not null) return byCode;
        }
        if (string.IsNullOrWhiteSpace(description)) return null;
        var key = DescriptionKey(description);
        return await db.SupplierItemMappings.AsNoTracking()
            .Where(m => m.SupplierId == supplierId && m.DescriptionKey == key).OrderByDescending(m => m.Id).FirstOrDefaultAsync(ct);
    }

    public static string DescriptionKey(string description) =>
        string.Join(' ', description.ToUpperInvariant().Split((char[])[' ', '\t', '-', ',', '.'], StringSplitOptions.RemoveEmptyEntries));

    public async Task<PostResult> PostAsync(int id, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoice = await db.PurchaseInvoices.Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, ct)
                      ?? throw new NotFoundException("Purchase invoice", id);
        if (invoice.Status != PurchaseInvoiceStatus.Draft) throw new BusinessRuleException("Only draft invoices can be posted.");
        var unmatched = invoice.Lines.Where(l => l.ProductId is null).Select(l => l.LineNo).ToList();
        if (unmatched.Count > 0) throw new BusinessRuleException($"Choose a product for line(s) {string.Join(", ", unmatched)} before posting.", "unmatched_lines");

        // Header discount/tax/charges are spread over lines by value so unit costs reflect the real cost
        var adjustment = invoice.GrandTotal - invoice.Subtotal;
        var productIds = invoice.Lines.Select(l => l.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var review = new List<PriceReviewItem>();

        foreach (var line in invoice.Lines)
        {
            var product = products[line.ProductId!.Value];
            var share = invoice.Subtotal == 0 ? 0 : adjustment * line.LineTotal / invoice.Subtotal;
            var unitCost = line.StockQty == 0 ? 0 : Math.Round((line.LineTotal + share) / line.StockQty, 4);
            var before = product.StockQuantity;

            await stock.ApplyAsync(new StockChange(product.Id, StockMovementType.Purchase, line.StockQty, unitCost,
                "PurchaseInvoice", invoice.Id, invoice.SupplierInvoiceNo), ct);

            var newCost = app.Stock.CostingMethod == "WeightedAverage" && before > 0
                ? Math.Round((before * product.CostPrice + line.StockQty * unitCost) / (before + line.StockQty), 4)
                : unitCost;
            if (newCost != product.CostPrice)
            {
                db.PriceHistory.Add(new PriceHistory { ProductId = product.Id, Field = "Cost", OldValue = product.CostPrice, NewValue = newCost,
                    Reason = $"Purchase {invoice.SupplierInvoiceNo}" });
                product.CostPrice = newCost;
            }

            // FR-INV-14: prices that no longer cover cost
            var min = product.MinSellingPrice ?? product.SellingPrice;
            if (product.SellingPrice < newCost) review.Add(new PriceReviewItem(product.Id, product.Name, newCost, product.SellingPrice, product.MinSellingPrice, "Selling price is below the new cost"));
            else if (min < newCost) review.Add(new PriceReviewItem(product.Id, product.Name, newCost, product.SellingPrice, product.MinSellingPrice, "Minimum price is below the new cost"));

            if (product.Status == ProductStatus.Draft && product.SellingPrice > 0) product.Status = ProductStatus.Active;

            await RememberMappingAsync(invoice.SupplierId, line, ct); // FR-INV-18 / FR-OCR-24
        }

        invoice.Status = PurchaseInvoiceStatus.Posted;
        invoice.PostedAt = DateTime.UtcNow;
        if (invoice.PaymentType == PurchasePaymentType.Cash) invoice.PaidAmount = invoice.GrandTotal;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new PostResult(await GetAsync(id, ct), review.DistinctBy(r => r.ProductId).ToList());
    }

    private async Task RememberMappingAsync(int supplierId, PurchaseInvoiceLine line, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(line.SupplierItemCode) && string.IsNullOrWhiteSpace(line.SupplierDescription)) return;
        var key = DescriptionKey(line.SupplierDescription ?? line.SupplierItemCode!);
        var mapping = await db.SupplierItemMappings.FirstOrDefaultAsync(m => m.SupplierId == supplierId &&
            (line.SupplierItemCode != null ? m.SupplierItemCode == line.SupplierItemCode : m.DescriptionKey == key), ct);
        if (mapping is null)
        {
            db.SupplierItemMappings.Add(new SupplierItemMapping
            {
                SupplierId = supplierId, SupplierItemCode = line.SupplierItemCode, DescriptionKey = key,
                PackUnitCode = line.PackUnitCode, ProductId = line.ProductId!.Value, UnitFactor = line.UnitFactor
            });
        }
        else
        {
            mapping.ProductId = line.ProductId!.Value;
            mapping.UnitFactor = line.UnitFactor;
            mapping.PackUnitCode = line.PackUnitCode;
            mapping.DescriptionKey = key;
        }
    }

    // FR-INV-15: Admin can unpost while all the received stock is still on hand
    public async Task<PurchaseInvoiceDetail> UnpostAsync(int id, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) throw new ForbiddenException("Only an Admin can unpost an invoice.");
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var invoice = await db.PurchaseInvoices.Include(i => i.Lines).ThenInclude(l => l.Product).FirstOrDefaultAsync(i => i.Id == id, ct)
                      ?? throw new NotFoundException("Purchase invoice", id);
        if (invoice.Status != PurchaseInvoiceStatus.Posted) throw new BusinessRuleException("Only posted invoices can be unposted.");
        if (invoice.PaymentType == PurchasePaymentType.Credit && invoice.PaidAmount > 0)
            throw new BusinessRuleException("Payments have been allocated to this invoice.");

        foreach (var group in invoice.Lines.GroupBy(l => l.ProductId!.Value))
        {
            var qty = group.Sum(l => l.StockQty);
            var product = group.First().Product!;
            if (product.StockQuantity < qty)
                throw new BusinessRuleException($"Some of {product.Name} from this invoice has already been sold. Use a purchase return instead.");
            await stock.ApplyAsync(new StockChange(product.Id, StockMovementType.PurchaseReturn, -qty, product.CostPrice,
                "PurchaseInvoice", invoice.Id, invoice.SupplierInvoiceNo, Note: "Invoice unposted"), ct);
        }
        invoice.Status = PurchaseInvoiceStatus.Draft;
        invoice.PostedAt = null;
        invoice.PaidAmount = 0;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task DeleteDraftAsync(int id, CancellationToken ct)
    {
        var invoice = await db.PurchaseInvoices.FindAsync([id], ct) ?? throw new NotFoundException("Purchase invoice", id);
        if (invoice.Status != PurchaseInvoiceStatus.Draft) throw new BusinessRuleException("Only drafts can be deleted.");
        await db.InvoiceDocuments.Where(d => d.PurchaseInvoiceId == id).ExecuteUpdateAsync(s => s.SetProperty(d => d.PurchaseInvoiceId, (int?)null), ct);
        db.PurchaseInvoices.Remove(invoice);
        await db.SaveChangesAsync(ct);
    }

    private static List<string> Warnings(PurchaseInvoice i)
    {
        var warnings = new List<string>();
        if (i.PrintedGrandTotal is not null && Math.Abs(i.PrintedGrandTotal.Value - i.GrandTotal) > Tolerance)
            warnings.Add($"Printed total LKR {i.PrintedGrandTotal:N2} does not match calculated total LKR {i.GrandTotal:N2}.");
        var unmatched = i.Lines.Count(l => l.ProductId is null);
        if (unmatched > 0) warnings.Add($"{unmatched} line(s) not matched to a product.");
        return warnings;
    }
}
