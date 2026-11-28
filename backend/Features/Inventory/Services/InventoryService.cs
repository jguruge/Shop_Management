using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Inventory.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Inventory.Services;

public class InventoryService(AppDbContext db, StockService stock, ICurrentUser currentUser)
{
    public async Task<PagedResult<StockMovementDto>> MovementsAsync(MovementQuery query, CancellationToken ct)
    {
        var q = db.StockMovements.AsNoTracking();
        if (query.ProductId is not null) q = q.Where(m => m.ProductId == query.ProductId);
        if (query.Type is not null) q = q.Where(m => m.Type == query.Type);
        if (query.From is not null) q = q.Where(m => m.OccurredAt >= ShopClock.StartOfDayUtc(query.From.Value));
        if (query.To is not null) q = q.Where(m => m.OccurredAt < ShopClock.StartOfDayUtc(query.To.Value.AddDays(1)));
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(m => EF.Functions.ILike(m.Product.Name, s) || EF.Functions.ILike(m.Product.Sku, s) ||
                             (m.ReferenceNo != null && EF.Functions.ILike(m.ReferenceNo, s)));
        }

        var canSeeCost = currentUser.CanSeeCost;
        return await q.OrderByDescending(m => m.OccurredAt).ThenByDescending(m => m.Id)
            .Select(m => new StockMovementDto(m.Id, m.ProductId, m.Product.Name, m.Product.Sku, m.Type, m.Quantity,
                canSeeCost ? m.UnitCost : null, m.BalanceAfter, m.Reason, m.ReferenceType, m.ReferenceId, m.ReferenceNo,
                m.Note, m.OccurredAt,
                db.Users.Where(u => u.Id == m.CreatedById).Select(u => u.FullName).FirstOrDefault()))
            .ToPagedAsync(query, ct);
    }

    public async Task<StockMovementDto> AdjustAsync(AdjustmentRequest request, CancellationToken ct)
    {
        var expectedSign = request.Reason is AdjustmentReason.Found ? 1 :
                           request.Reason is AdjustmentReason.CountCorrection ? 0 : -1;
        if (expectedSign == 1 && request.Quantity < 0 || expectedSign == -1 && request.Quantity > 0)
            throw new BusinessRuleException(expectedSign == 1
                ? "'Found' adjustments add stock; enter a positive quantity."
                : "This reason removes stock; enter a negative quantity.");

        var product = await db.Products.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.ProductId, ct)
                      ?? throw new NotFoundException(nameof(Product), request.ProductId);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var movement = await stock.ApplyAsync(new StockChange(product.Id, StockMovementType.Adjustment, request.Quantity,
            product.CostPrice, "Adjustment", null, null, request.Reason, request.Note), ct);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return (await MovementsAsync(new MovementQuery { ProductId = product.Id, PageSize = 1 }, ct)).Items[0];
    }

    // FR-INV-26
    public async Task<IReadOnlyList<ReorderSuggestion>> ReorderSuggestionsAsync(CancellationToken ct)
    {
        var products = await db.Products.AsNoTracking()
            .Where(p => p.Status == ProductStatus.Active && p.StockQuantity <= p.ReorderLevel && p.ReorderLevel > 0)
            .OrderBy(p => p.StockQuantity - p.ReorderLevel)
            .Select(p => new { p.Id, p.Sku, p.Name, Brand = p.Brand != null ? p.Brand.Name : null, p.StockQuantity, p.ReorderLevel, p.ReorderQuantity })
            .ToListAsync(ct);

        var ids = products.Select(p => p.Id).ToList();
        var lastPurchases = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(l => l.ProductId != null && ids.Contains(l.ProductId.Value) && l.PurchaseInvoice.Status == PurchaseInvoiceStatus.Posted)
            .OrderByDescending(l => l.PurchaseInvoice.InvoiceDate).ThenByDescending(l => l.Id)
            .Select(l => new { ProductId = l.ProductId!.Value, Supplier = l.PurchaseInvoice.Supplier.Name, l.RatePerPack, l.UnitFactor, l.PurchaseInvoice.InvoiceDate })
            .ToListAsync(ct);
        var byProduct = lastPurchases.GroupBy(l => l.ProductId).ToDictionary(g => g.Key, g => g.First());

        return products.Select(p =>
        {
            var last = byProduct.GetValueOrDefault(p.Id);
            var suggested = p.ReorderQuantity > 0 ? p.ReorderQuantity : Math.Max(p.ReorderLevel * 2 - p.StockQuantity, 1);
            return new ReorderSuggestion(p.Id, p.Sku, p.Name, p.Brand, p.StockQuantity, p.ReorderLevel, suggested,
                last?.Supplier, last is null || !currentUser.CanSeeCost ? null : Math.Round(last.RatePerPack / last.UnitFactor, 2),
                last?.InvoiceDate);
        }).ToList();
    }

    // FR-INV-25
    public async Task<IReadOnlyList<ValuationRow>> ValuationAsync(string groupBy, CancellationToken ct)
    {
        var rows = await db.Products.AsNoTracking()
            .Where(p => p.Status != ProductStatus.Inactive || p.StockQuantity != 0)
            .Select(p => new
            {
                Group = groupBy == "brand" ? (p.Brand != null ? p.Brand.Name : "No brand")
                      : groupBy == "type" ? (p.ProductType != null ? p.ProductType.Name : "No type")
                      : (p.Category != null ? p.Category.Name : "Uncategorised"),
                p.StockQuantity, p.CostPrice, p.SellingPrice
            }).ToListAsync(ct);

        return rows.GroupBy(r => r.Group)
            .Select(g => new ValuationRow(g.Key, g.Count(), g.Sum(r => r.StockQuantity),
                Math.Round(g.Sum(r => Math.Max(r.StockQuantity, 0) * r.CostPrice), 2),
                Math.Round(g.Sum(r => Math.Max(r.StockQuantity, 0) * r.SellingPrice), 2)))
            .OrderByDescending(r => r.CostValue).ToList();
    }
}
