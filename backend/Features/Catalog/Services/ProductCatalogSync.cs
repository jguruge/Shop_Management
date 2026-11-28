using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Catalog.Services;

// Keeps the oil filters of the Sakura list under Product creation ("Oil Filters" type), one product per filter number.
// Runs after the filter list is loaded or a newer price list is applied; the ProductCatalogData migration did the first fill.
public static class ProductCatalogSync
{
    public const string OilFilterType = "Oil Filters";
    public const string SparePartsCategory = "Vehicle-SpareParts";

    // SC- numbers are the distributor's; the shop goes by Sakura's own C- number for those filters (SC-1706 = C-1706).
    // The SC- number stays in FilterCatalog, where price lists are matched by it.
    public static string OilFilterCode(string partNo, string? makerNo) =>
        partNo.StartsWith("SC-", StringComparison.OrdinalIgnoreCase) && !string.IsNullOrEmpty(makerNo) && !makerNo.Equals(partNo, StringComparison.OrdinalIgnoreCase)
            ? makerNo : partNo;

    public static string OilFilterName(string brand, string partNo, string? makerNo)
    {
        var code = OilFilterCode(partNo, makerNo);
        return code == partNo && !string.IsNullOrEmpty(makerNo) && !makerNo.Equals(partNo, StringComparison.OrdinalIgnoreCase)
            ? $"{brand} oil filter {partNo} ({makerNo})" : $"{brand} oil filter {code}";
    }

    public static async Task SyncOilFiltersAsync(AppDbContext db, CancellationToken ct)
    {
        var filters = await db.FilterCatalog.AsNoTracking().Where(f => f.Kind == FilterKind.Oil)
            .OrderBy(f => f.Id).ToListAsync(ct);
        if (filters.Count == 0) return;

        var type = await db.ProductTypes.FirstOrDefaultAsync(t => t.Name.ToLower() == OilFilterType.ToLower(), ct);
        if (type is null)
        {
            var category = await db.Categories.FirstOrDefaultAsync(c => c.Name.ToLower() == SparePartsCategory.ToLower(), ct)
                           ?? db.Categories.Add(new Category { Name = SparePartsCategory }).Entity;
            type = db.ProductTypes.Add(new ProductType { Name = OilFilterType, Category = category, HasVehicleCompatibility = true }).Entity;
        }

        var catalog = await db.ProductCatalog.ToListAsync(ct);
        var byCode = catalog.Where(i => i.Code != null).GroupBy(i => i.Code!).ToDictionary(g => g.Key, g => g.First());
        var byFilter = catalog.Where(i => i.FilterCatalogItemId != null).GroupBy(i => i.FilterCatalogItemId!.Value).ToDictionary(g => g.Key, g => g.First());
        foreach (var group in filters.GroupBy(f => f.PartNo))
        {
            var ids = group.Select(f => f.Id).ToList();
            var first = group.First();
            var code = OilFilterCode(first.PartNo, first.MakerNo);
            var fits = string.Join("; ", group.OrderBy(f => f.MakeGroup).Select(f => $"{f.MakeGroup}: {f.Applications}"));
            if (fits.Length > 2000) fits = fits[..2000];
            var item = ids.Select(id => byFilter.GetValueOrDefault(id)).FirstOrDefault(i => i is not null)
                       ?? byCode.GetValueOrDefault(code) ?? byCode.GetValueOrDefault(first.PartNo);
            if (item is not null)
            {
                // Only refresh entries that came from the filter list
                if (item.FilterCatalogItemId is null) continue;
                item.Applications = fits;
                continue;
            }
            item = new ProductCatalogItem
            {
                ProductType = type, Name = OilFilterName(first.Brand, first.PartNo, first.MakerNo), Code = code,
                Applications = fits, FilterCatalogItemId = first.Id, Source = first.Source
            };
            db.ProductCatalog.Add(item);
            byCode[code] = item;
        }
        await db.SaveChangesAsync(ct);
    }
}
