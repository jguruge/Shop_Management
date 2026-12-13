using Microsoft.EntityFrameworkCore;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;
using Unit = QuestPDF.Infrastructure.Unit;

namespace ShopManagement.Api.Features.Products.Services;

// Generate price list: chosen products and columns as a branded PDF (same letterhead and colours as reports)
public class PriceSheetService(AppDbContext db, SettingsService settings, ICurrentUser currentUser)
{
    private record Col(string Key, string Header, bool Numeric, float Width);

    // Order they print in; the item name always comes first
    private static readonly Col[] All =
    [
        new("sku", "Code", false, 2.2f), new("brand", "Brand", false, 2f), new("type", "Product type", false, 3f),
        new("category", "Category", false, 2.4f), new("unit", "Unit", false, 1.2f), new("description", "Description", false, 5f),
        new("min", "Minimum price", true, 2.2f), new("max", "Maximum price", true, 2.2f), new("garage", "Garage price", true, 2.2f),
        new("cost", "Cost Price", true, 2.2f),
    ];

    private record Row(int Id, string Name, string Sku, string? Brand, string? Type, string? Category, string? Unit, string? Description,
        decimal Max, decimal? Min, decimal? Garage, decimal Cost);

    public async Task<(byte[] Pdf, string FileName)> PdfAsync(PriceSheetRequest r, CancellationToken ct)
    {
        var ids = r.ProductIds.Distinct().ToList();
        if (ids.Count == 0) throw new BusinessRuleException("Add at least one item to the price list.");
        if (ids.Count > 2000) throw new BusinessRuleException("A price list can have at most 2,000 items.");
        var wanted = (r.Columns ?? ["sku", "unit", "min", "max"]).Select(c => c.ToLowerInvariant()).ToHashSet();
        if (wanted.Contains("cost") && !currentUser.CanSeeCost)
            throw new ForbiddenException("Only managers and admins can include cost price in a PDF.");
        var cols = All.Where(c => wanted.Contains(c.Key)).ToList();
        var issue = r.IssueDate ?? ShopClock.Today;
        if (r.ValidUntil is not null && r.ValidUntil < issue) throw new BusinessRuleException("'Valid until' must be on or after the issue date.");

        var rows = await db.Products.AsNoTracking().Where(p => ids.Contains(p.Id))
            .Select(p => new Row(p.Id, p.Name, p.Sku, p.Brand != null ? p.Brand.Name : null, p.ProductType != null ? p.ProductType.Name : null,
                p.Category != null ? p.Category.Name : null, p.Unit != null ? p.Unit.Symbol : null, p.Description,
                p.SellingPrice, p.MinSellingPrice, p.GaragePrice, p.CostPrice))
            .ToListAsync(ct);
        // Keep the order the user put the items in
        var order = ids.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i);
        rows = rows.OrderBy(x => order[x.Id]).ToList();

        var groupBy = r.GroupBy?.ToLowerInvariant() ?? "type";
        var groups = groupBy switch
        {
            "category" => rows.GroupBy(x => x.Category ?? "Other").Select(g => (g.Key, g.ToList())).ToList(),
            "none" => [(string.Empty, rows)],
            _ => rows.GroupBy(x => x.Type ?? x.Category ?? "Other").Select(g => (g.Key, g.ToList())).ToList(),
        };

        var shop = (await settings.GetAsync(ct)).Shop;
        var preparedBy = currentUser.Id is int uid ? await db.Users.Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        var title = string.IsNullOrWhiteSpace(r.Title) ? "Price list" : r.Title.Trim();
        var pdf = Build(shop, title, issue, r.ValidUntil, string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim(), preparedBy, cols, groups, rows.Count);
        var name = new string(title.Select(ch => char.IsLetterOrDigit(ch) ? ch : '-').ToArray()).Trim('-');
        return (pdf, $"{(name.Length == 0 ? "price-list" : name)}-{issue:yyyy-MM-dd}.pdf");
    }

    private static string Value(Row x, string key) => key switch
    {
        "sku" => x.Sku,
        "brand" => x.Brand ?? "—",
        "type" => x.Type ?? "—",
        "category" => x.Category ?? "—",
        "unit" => x.Unit ?? "—",
        "description" => x.Description is null ? "" : string.Join(" ", x.Description.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)),
        "min" => x.Min is null ? "—" : PdfStyles.Money(x.Min.Value),
        "max" => PdfStyles.Money(x.Max),
        "garage" => x.Garage is null ? "—" : PdfStyles.Money(x.Garage.Value),
        "cost" => PdfStyles.Money(x.Cost),
        _ => ""
    };

    private static byte[] Build(ShopProfile shop, string title, DateOnly issue, DateOnly? validUntil, string? notes, string? preparedBy,
        List<Col> cols, List<(string Key, List<Row> Rows)> groups, int count)
    {
        // Wide tables (many columns or descriptions) go landscape
        var landscape = cols.Sum(c => c.Width) > 14;
        return Document.Create(doc => doc.Page(page =>
        {
            page.Size(landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(12, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(8.5f).FontColor(PdfBrand.Ink));

            page.Header().Column(col =>
            {
                col.Item().Element(c => PdfStyles.LetterHead(c, shop));
                col.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text("PRICE LIST").FontSize(18).Bold().FontColor(PdfBrand.NavyDeep).LetterSpacing(0.04f);
                        c.Item().Width(48).Height(2.5f).Background(PdfBrand.Amber);
                        if (!title.Equals("Price list", StringComparison.OrdinalIgnoreCase))
                            c.Item().PaddingTop(4).Text(title).FontSize(10.5f).SemiBold().FontColor(PdfBrand.Navy);
                    });
                    row.ConstantItem(180).Column(c =>
                    {
                        void Fact(string label, string value) => c.Item().Row(x =>
                        {
                            x.ConstantItem(70).Text(label).FontColor(PdfBrand.Muted);
                            x.RelativeItem().AlignRight().Text(value).SemiBold();
                        });
                        Fact("Issue date", issue.ToString("dd MMM yyyy"));
                        if (validUntil is not null) Fact("Valid until", validUntil.Value.ToString("dd MMM yyyy"));
                        Fact("Items", count.ToString("N0"));
                        if (preparedBy is not null) Fact("Prepared by", preparedBy);
                    });
                });
                col.Item().PaddingTop(4).AlignRight().Text("All prices in LKR").FontSize(7).Italic().FontColor(PdfBrand.Muted);
            });

            page.Content().PaddingTop(6).Column(col =>
            {
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c =>
                    {
                        c.ConstantColumn(22);
                        c.RelativeColumn(cols.Count == 0 ? 10 : 5.5f);
                        foreach (var k in cols) c.RelativeColumn(k.Width);
                    });
                    table.Header(h =>
                    {
                        void Head(string text, bool right)
                        {
                            var cell = h.Cell().Background(PdfBrand.Navy).PaddingVertical(5).PaddingHorizontal(4);
                            (right ? cell.AlignRight() : cell.AlignLeft()).Text(text).FontSize(8).Bold().FontColor(Colors.White);
                        }
                        Head("#", false); Head("Item", false);
                        foreach (var k in cols) Head(k.Header, k.Numeric);
                    });
                    var n = 0;
                    foreach (var (key, items) in groups)
                    {
                        if (key.Length > 0)
                            table.Cell().ColumnSpan((uint)(cols.Count + 2)).Background(PdfBrand.AmberSoft).BorderBottom(0.8f).BorderColor(PdfBrand.Amber)
                                .PaddingVertical(4).PaddingHorizontal(4).Text(t =>
                                {
                                    t.Span(key).Bold().FontColor(PdfBrand.NavyDeep);
                                    t.Span($"  ·  {items.Count} item{(items.Count == 1 ? "" : "s")}").FontSize(7).FontColor(PdfBrand.Muted);
                                });
                        for (var i = 0; i < items.Count; i++)
                        {
                            var x = items[i];
                            n++;
                            var bg = i % 2 == 1 ? PdfBrand.Zebra : "#FFFFFF";
                            IContainer Cell() => table.Cell().Background(bg).BorderBottom(0.4f).BorderColor(PdfBrand.Line).PaddingVertical(4).PaddingHorizontal(4);
                            Cell().Text(n.ToString()).FontColor(PdfBrand.Muted);
                            Cell().Text(x.Name).SemiBold();
                            foreach (var k in cols)
                            {
                                var text = Value(x, k.Key);
                                if (k.Numeric) Cell().AlignRight().Text(text).SemiBold().FontColor(k.Key == "max" ? PdfBrand.NavyDeep : PdfBrand.Ink);
                                else if (k.Key == "description") Cell().Text(text).FontSize(7.5f);
                                else Cell().Text(text).FontColor(k.Key == "sku" ? PdfBrand.Muted : PdfBrand.Ink);
                            }
                        }
                    }
                });

                if (notes is not null)
                    col.Item().PaddingTop(12).Background(PdfBrand.AmberSoft).BorderLeft(3).BorderColor(PdfBrand.Amber).Padding(8).Text(t =>
                    {
                        t.Span("Notes  ").Bold().FontColor(PdfBrand.NavyDeep);
                        t.Span(notes);
                    });
                col.Item().PaddingTop(8).Text("Prices are subject to change without notice and to availability of stock.").FontSize(7).Italic().FontColor(PdfBrand.Muted);
            });

            page.Footer().Element(c => PdfStyles.Footer(c, shop, $"Price list issued {issue:dd MMM yyyy}"));
        })).GeneratePdf();
    }
}
