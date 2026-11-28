using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Data;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Catalog.Services;

// Product names per product type, which product registration offers as a searchable list
public class ProductCatalogService(AppDbContext db)
{
    public async Task<PagedResult<ProductCatalogItemDto>> ListAsync(int? categoryId, int? productTypeId, string? search, bool includeInactive, bool notRegistered, int page, int pageSize, CancellationToken ct)
    {
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 500);
        var q = db.ProductCatalog.AsNoTracking().Where(i => includeInactive || i.IsActive);
        if (categoryId is not null) q = q.Where(i => i.ProductType.CategoryId == categoryId);
        if (productTypeId is not null) q = q.Where(i => i.ProductTypeId == productTypeId);
        // Only names nobody has registered as a product yet (Purchase request › Not stocked yet)
        if (notRegistered)
            q = q.Where(i => !db.Products.Any(p => p.ProductCatalogItemId == i.Id || (p.ProductTypeId == i.ProductTypeId && p.Name.ToLower() == i.Name.ToLower())));
        // Every word must match the name, the code or the vehicles it fits, in any order
        foreach (var word in (search ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var like = $"%{word}%";
            q = q.Where(i => EF.Functions.ILike(i.Name, like) || (i.Code != null && EF.Functions.ILike(i.Code, like)) ||
                             (i.Applications != null && EF.Functions.ILike(i.Applications, like)));
        }
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(i => i.ProductType.Name).ThenBy(i => i.Name)
            .Skip((page - 1) * pageSize).Take(pageSize)
            .Select(i => new ProductCatalogItemDto(i.Id, i.ProductTypeId, i.ProductType.Name, i.ProductType.Category.Name, i.Name, i.Code, i.Applications,
                i.PackSize, i.PackUnit, i.WholesalePrice, i.RetailPrice, i.IsActive, i.Source,
                db.Products.Any(p => p.ProductCatalogItemId == i.Id || (p.ProductTypeId == i.ProductTypeId && p.Name.ToLower() == i.Name.ToLower())),
                i.FilterCatalogItemId))
            .ToListAsync(ct);
        return new PagedResult<ProductCatalogItemDto>(items, total, page, pageSize);
    }

    public async Task<IReadOnlyList<ProductCatalogTypeCount>> CountsAsync(CancellationToken ct) =>
        await db.ProductCatalog.Where(i => i.IsActive).GroupBy(i => i.ProductTypeId)
            .Select(g => new ProductCatalogTypeCount(g.Key, g.Count())).ToListAsync(ct);

    public async Task<ProductCatalogItemDto> GetAsync(int id, CancellationToken ct) =>
        await db.ProductCatalog.AsNoTracking().Where(i => i.Id == id)
            .Select(i => new ProductCatalogItemDto(i.Id, i.ProductTypeId, i.ProductType.Name, i.ProductType.Category.Name, i.Name, i.Code, i.Applications,
                i.PackSize, i.PackUnit, i.WholesalePrice, i.RetailPrice, i.IsActive, i.Source,
                db.Products.Any(p => p.ProductCatalogItemId == i.Id || (p.ProductTypeId == i.ProductTypeId && p.Name.ToLower() == i.Name.ToLower())),
                i.FilterCatalogItemId))
            .FirstOrDefaultAsync(ct) ?? throw new NotFoundException("Product", id);

    public async Task<ProductCatalogItemDto> SaveAsync(int? id, SaveProductCatalogItemRequest r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        var code = string.IsNullOrWhiteSpace(r.Code) ? null : r.Code.Trim().ToUpperInvariant();
        if (name.Length == 0) throw new BusinessRuleException("Enter the product name.");
        if (!await db.ProductTypes.AnyAsync(t => t.Id == r.ProductTypeId, ct)) throw new BusinessRuleException("Choose the product type.");
        if (await db.ProductCatalog.AnyAsync(i => i.Id != id && i.ProductTypeId == r.ProductTypeId && i.Name.ToLower() == name.ToLower(), ct))
            throw new BusinessRuleException($"\"{name}\" is already listed under this product type.", "duplicate");
        if (code is not null && await db.ProductCatalog.AnyAsync(i => i.Id != id && i.Code == code, ct))
            throw new BusinessRuleException($"Code {code} is already used by another product.", "duplicate");

        var item = id is null
            ? db.ProductCatalog.Add(new ProductCatalogItem { Name = name, Source = "Added by hand" }).Entity
            : await db.ProductCatalog.FindAsync([id.Value], ct) ?? throw new NotFoundException("Product", id);
        item.ProductTypeId = r.ProductTypeId;
        item.Name = name;
        item.Code = code;
        item.Applications = string.IsNullOrWhiteSpace(r.Applications) ? null : r.Applications.Trim();
        item.PackSize = r.PackSize;
        item.PackUnit = string.IsNullOrWhiteSpace(r.PackUnit) ? null : r.PackUnit.Trim();
        item.WholesalePrice = r.WholesalePrice;
        item.RetailPrice = r.RetailPrice;
        item.IsActive = r.IsActive;
        await db.SaveChangesAsync(ct);
        return await GetAsync(item.Id, ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var item = await db.ProductCatalog.FindAsync([id], ct) ?? throw new NotFoundException("Product", id);
        db.ProductCatalog.Remove(item);
        await SafeDelete.SaveAsync(db, $"{item.Name} is still in use.", ct);
    }
}
