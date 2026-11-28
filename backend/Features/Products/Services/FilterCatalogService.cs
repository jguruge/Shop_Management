using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Products.Services;

// Filter finder: a filter code gives the vehicles it fits; a vehicle gives the filters that fit it
public class FilterCatalogService(AppDbContext db)
{
    public async Task<PagedResult<FilterCatalogItemDto>> SearchAsync(FilterCatalogQuery query, CancellationToken ct)
    {
        var q = db.FilterCatalog.AsNoTracking().AsQueryable();
        if (query.Kind is not null) q = q.Where(f => f.Kind == query.Kind);
        if (!string.IsNullOrWhiteSpace(query.Make)) q = q.Where(f => f.MakeGroup == query.Make);

        var exact = "";
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            // Every word must match somewhere: "toyota hiace" = make Toyota + Hiace in the applications.
            // Codes match with or without the dash: "sc101", "C-1121", "c 1121"
            exact = CodeKey(query.Search);
            foreach (var word in query.Search.Split([' ', ',', '/'], StringSplitOptions.RemoveEmptyEntries))
            {
                var text = $"%{word}%";
                var code = $"%{CodeKey(word)}%";
                q = q.Where(f => EF.Functions.ILike(f.PartNo.Replace("-", ""), code) ||
                                 (f.MakerNo != null && EF.Functions.ILike(f.MakerNo.Replace("-", ""), code)) ||
                                 (f.CrossReference != null && EF.Functions.ILike(f.CrossReference.Replace("-", ""), code)) ||
                                 EF.Functions.ILike(f.MakeGroup, text) || EF.Functions.ILike(f.Applications, text));
            }
        }

        var page = await q
            .OrderByDescending(f => f.PartNo.Replace("-", "").ToUpper() == exact || (f.MakerNo != null && f.MakerNo.Replace("-", "").ToUpper() == exact))
            // Oil filters first: they are what the shop sells most
            .ThenBy(f => f.Kind == FilterKind.Oil ? 0 : f.Kind == FilterKind.Fuel ? 1 : f.Kind == FilterKind.Air ? 2 : f.Kind == FilterKind.Cabin ? 3 : 4)
            .ThenBy(f => f.MakeGroup).ThenBy(f => f.PartNo)
            .ToPagedAsync(query, ct);

        var ids = page.Items.Select(f => f.Id).ToList();
        var products = await ProductsForAsync(ids, ct);
        return new PagedResult<FilterCatalogItemDto>(page.Items.Select(f => ToDto(f, products)).ToList(), page.Total, page.Page, page.PageSize);
    }

    public async Task<FilterCatalogItemDto> GetAsync(int id, CancellationToken ct)
    {
        var item = await db.FilterCatalog.AsNoTracking().FirstOrDefaultAsync(f => f.Id == id, ct)
                   ?? throw new NotFoundException(nameof(FilterCatalogItem), id);
        return ToDto(item, await ProductsForAsync([id], ct));
    }

    public async Task<IReadOnlyList<FilterMakeDto>> MakesAsync(FilterKind? kind, CancellationToken ct) =>
        await db.FilterCatalog.AsNoTracking().Where(f => kind == null || f.Kind == kind)
            .GroupBy(f => f.MakeGroup).OrderBy(g => g.Key).Select(g => new FilterMakeDto(g.Key, g.Count()))
            .ToListAsync(ct);

    private async Task<ILookup<int, FilterProductDto>> ProductsForAsync(List<int> ids, CancellationToken ct) =>
        (await db.Products.AsNoTracking().Where(p => p.FilterCatalogItemId != null && ids.Contains(p.FilterCatalogItemId.Value))
            .Select(p => new { Id = p.FilterCatalogItemId!.Value, Product = new FilterProductDto(p.Id, p.Name, p.Sku, p.StockQuantity,
                p.Unit != null ? p.Unit.Symbol : null, p.SellingPrice, p.Status) })
            .ToListAsync(ct)).ToLookup(x => x.Id, x => x.Product);

    private static FilterCatalogItemDto ToDto(FilterCatalogItem f, ILookup<int, FilterProductDto> products) =>
        new(f.Id, f.Brand, f.Kind, f.PartNo, f.MakerNo, f.CrossReference, f.MakeGroup, f.Applications, f.ListPrice, f.Source, products[f.Id].ToList());

    private static string CodeKey(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToUpperInvariant();
}
