using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Catalog.Services;

// Bearing, Joint and Brake washer finders: search parts listed under Product creation by part number or by the vehicles they fit.
// Each list is a few hundred rows, so it is filtered in memory.
public class CatalogFinderService(AppDbContext db)
{
    // Most specific first: "Hub taper roller bearing" must not count as "Taper roller bearing" or "Hub bearing"
    private static readonly string[] BearingKinds =
    [
        "Hub taper roller", "Taper roller", "Hub", "Ball", "Clutch", "Timing", "Gear box", "Steering", "A/C", "Pinion"
    ];

    // family → which product types it covers and how its results are grouped
    private record Family(string TypeLike, Func<Row, string> Group, Func<string, double> Order, bool NameHasBrand = true);

    private static readonly Dictionary<string, Family> Families = new(StringComparer.OrdinalIgnoreCase)
    {
        // Bearings are grouped by bearing type, taken from the name ("NSK 6201ZZCM Ball bearing")
        ["bearings"] = new("%bearing%",
            r => BearingKinds.FirstOrDefault(k => r.Name.Contains($" {k} bearing", StringComparison.OrdinalIgnoreCase)) ?? "Other",
            g => Array.IndexOf(BearingKinds, g) is var i && i < 0 ? 99 : i),
        // Joints are grouped by make, the part before ":" in the vehicles ("Toyota: HIACE LH 50, 60")
        ["joints"] = new("%joint%",
            r => PrefixOf(r) ?? "Other",
            g => g == "Other" ? 99 : g.StartsWith("Steering", StringComparison.OrdinalIgnoreCase) ? 98 : 0),
        // Brake washers are grouped by cup size, the part before ":" ("5/8\": CARINA/LITEACE REAR"), smallest first
        ["washers"] = new("%washer%", r => PrefixOf(r) ?? "Other", InchesOf, NameHasBrand: false),
    };

    private static string? PrefixOf(Row r) => r.Applications?.Split(':', 2) is [var prefix, _] ? prefix.Trim() : null;

    // "1-1/8\"" → 1.125, "5/8\"" → 0.625, "40 mm" → 1.575; anything else sorts last
    private static double InchesOf(string size)
    {
        var s = size.Trim().TrimEnd('"');
        if (s.EndsWith("mm") && double.TryParse(s[..^2].Trim(), out var mm)) return mm / 25.4;
        var whole = 0d;
        if (s.Split('-', 2) is [var w, var rest] && double.TryParse(w, out var wv)) { whole = wv; s = rest; }
        if (s.Split('/') is [var n, var d] && double.TryParse(n, out var nv) && double.TryParse(d, out var dv) && dv != 0) return whole + nv / dv;
        return double.TryParse(s, out var v) ? whole + v : 999;
    }

    private record Row(int Id, string Name, string? Code, string? Applications);

    // Part numbers match with or without dashes, spaces and slashes: "6201zz", "VBT 17Z-1", "gut11"
    private static string Key(string? s) => new((s ?? "").Where(char.IsLetterOrDigit).Select(char.ToUpperInvariant).ToArray());

    private static Family FamilyOf(string family) =>
        Families.TryGetValue(family, out var f) ? f : throw new NotFoundException("Finder", family);

    private async Task<List<Row>> RowsAsync(Family family, CancellationToken ct) =>
        await db.ProductCatalog.AsNoTracking()
            .Where(i => i.IsActive && EF.Functions.ILike(i.ProductType.Name, family.TypeLike))
            .Select(i => new Row(i.Id, i.Name, i.Code, i.Applications)).ToListAsync(ct);

    public async Task<IReadOnlyList<FinderGroupCount>> GroupsAsync(string family, CancellationToken ct)
    {
        var f = FamilyOf(family);
        return (await RowsAsync(f, ct)).GroupBy(f.Group).Select(g => new FinderGroupCount(g.Key, g.Count()))
            .OrderBy(g => f.Order(g.Group)).ThenBy(g => g.Group).ToList();
    }

    public async Task<PagedResult<CatalogFinderItem>> SearchAsync(string family, string? search, string? group, int page, int pageSize, CancellationToken ct)
    {
        var f = FamilyOf(family);
        page = Math.Max(page, 1);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var rows = await RowsAsync(f, ct);
        if (!string.IsNullOrWhiteSpace(group)) rows = rows.Where(r => f.Group(r).Equals(group, StringComparison.OrdinalIgnoreCase)).ToList();

        var words = (search ?? "").Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        var exact = Key(search);
        // Every word must match the part number, its name or the vehicles it fits
        var hits = rows.Where(r => words.All(w =>
                (Key(w).Length > 0 && Key(r.Code).Contains(Key(w))) ||
                r.Name.Contains(w, StringComparison.OrdinalIgnoreCase) ||
                (r.Applications?.Contains(w, StringComparison.OrdinalIgnoreCase) ?? false)))
            .OrderByDescending(r => exact.Length > 0 && Key(r.Code).StartsWith(exact))
            .ThenBy(r => f.Order(f.Group(r))).ThenBy(f.Group)
            .ThenBy(r => r.Code)
            .ToList();

        var pageRows = hits.Skip((page - 1) * pageSize).Take(pageSize).ToList();
        var ids = pageRows.Select(r => r.Id).ToList();
        var names = pageRows.Select(r => r.Name.ToLower()).ToList();
        // Products registered from these parts (linked, or registered under the same name before the link existed)
        var products = await db.Products.AsNoTracking()
            .Where(p => (p.ProductCatalogItemId != null && ids.Contains(p.ProductCatalogItemId.Value)) || names.Contains(p.Name.ToLower()))
            .Select(p => new { p.ProductCatalogItemId, Name = p.Name.ToLower(), Dto = new FinderProductDto(p.Id, p.Name, p.Sku, p.StockQuantity, p.Unit != null ? p.Unit.Symbol : null, p.SellingPrice) })
            .ToListAsync(ct);

        var items = pageRows.Select(r => new CatalogFinderItem(r.Id, r.Name, r.Code, f.NameHasBrand ? r.Name.Split(' ', 2)[0] : null, f.Group(r), r.Applications,
            products.Where(p => p.ProductCatalogItemId == r.Id || p.Name == r.Name.ToLower()).Select(p => p.Dto).DistinctBy(p => p.Id).ToList())).ToList();
        return new PagedResult<CatalogFinderItem>(items, hits.Count, page, pageSize);
    }
}
