using Microsoft.EntityFrameworkCore;
using QRCoder;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;

namespace ShopManagement.Api.Features.Products.Services;

public class QrService(AppDbContext db, ProductService products, SettingsService settings, ICurrentUser currentUser)
{
    public async Task<QrScanResult> ScanAsync(string code, CancellationToken ct)
    {
        var id = await products.LookupAsync(code, ct) ?? throw new NotFoundException("Product with code", code);
        var d = await products.GetAsync(id, ct);
        return new QrScanResult(d.Id, d.Name, d.Sku, d.QrCode, d.Status, d.HasPhoto, d.SellingPrice, d.PriceRange,
            currentUser.CanSeeCost ? d.CostPrice : null, currentUser.CanSeeCost ? d.MarginPercent : null,
            d.StockQuantity, d.UnitSymbol, d.StockStatus, d.ShelfLocation, d);
    }

    // FR-QR-30: never exposes minimum price, cost or stock
    public async Task<PublicQrResult> PublicAsync(string code, CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        if (!app.Qr.PublicPage) throw new ForbiddenException("Public product pages are turned off.");
        var p = await db.Products.AsNoTracking().Include(x => x.Brand).Include(x => x.Unit)
            .Include(x => x.AttributeValues).ThenInclude(v => v.AttributeDefinition)
            .FirstOrDefaultAsync(x => x.QrCode == code.ToUpperInvariant() && x.Status == ProductStatus.Active, ct)
            ?? throw new NotFoundException("Product", code);
        var attributes = p.AttributeValues.Where(v => v.AttributeDefinition.ShowOnQr && v.AttributeDefinition.IsActive)
            .OrderBy(v => v.AttributeDefinition.DisplayOrder)
            .Select(v => new ProductAttributeDto(v.AttributeDefinitionId, v.AttributeDefinition.Name, v.AttributeDefinition.Code,
                v.AttributeDefinition.DataType, v.AttributeDefinition.Unit, v.Value, true, v.AttributeDefinition.ShowOnLabel, true))
            .ToList();
        return new PublicQrResult(p.Name, p.Brand?.Name, p.SellingPrice, p.Unit?.Symbol, p.PhotoStorageKey != null,
            attributes, app.Shop.Name, app.Shop.Phone);
    }

    public async Task<byte[]> PngAsync(int productId, int pixelsPerModule, CancellationToken ct)
    {
        var url = await UrlAsync(productId, ct);
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(Math.Clamp(pixelsPerModule, 2, 40));
    }

    public async Task<string> SvgAsync(int productId, CancellationToken ct)
    {
        var url = await UrlAsync(productId, ct);
        using var data = QRCodeGenerator.GenerateQrCode(url, QRCodeGenerator.ECCLevel.M);
        return new SvgQRCode(data).GetGraphic(10);
    }

    private async Task<string> UrlAsync(int productId, CancellationToken ct)
    {
        var code = await db.Products.Where(p => p.Id == productId).Select(p => p.QrCode).FirstOrDefaultAsync(ct)
                   ?? throw new NotFoundException(nameof(Product), productId);
        return (await settings.GetAsync(ct)).Qr.BaseUrl + code;
    }

    // FR-QR-10..13: printable labels as PDF
    public async Task<byte[]> LabelsPdfAsync(LabelRequest request, CancellationToken ct)
    {
        if (request.Items.Count == 0) throw new BusinessRuleException("Choose at least one product.");
        if (request.Items.Sum(i => (long)Math.Clamp(i.Copies, 1, 500)) > 10_000)
            throw new BusinessRuleException("A print run can contain at most 10,000 labels.");
        var app = await settings.GetAsync(ct);
        var showPrice = request.ShowPrice ?? app.Qr.ShowPriceOnLabel;
        var showDescription = request.ShowDescription ?? true;
        var ids = request.Items.Select(i => i.ProductId).Distinct().ToList();

        var rows = await db.Products.AsNoTracking()
            .Where(p => ids.Contains(p.Id))
            .Select(p => new
            {
                p.Id, p.Name, p.Sku, p.Description, p.SellingPrice, Unit = p.Unit != null ? p.Unit.Symbol : null,
                Attributes = p.AttributeValues.Where(v => v.AttributeDefinition.ShowOnLabel)
                    .OrderBy(v => v.AttributeDefinition.DisplayOrder)
                    .Select(v => v.Value + (v.AttributeDefinition.Unit != null ? " " + v.AttributeDefinition.Unit : "")).ToList()
            }).ToListAsync(ct);
        var byId = rows.ToDictionary(r => r.Id);

        var labels = request.Items.Where(i => byId.ContainsKey(i.ProductId))
            .SelectMany(i => Enumerable.Repeat(byId[i.ProductId], Math.Clamp(i.Copies, 1, 500)))
            .Select(r => new Label(r.Name, r.Sku, string.Join(" · ", r.Attributes),
                showDescription && !string.IsNullOrWhiteSpace(r.Description) ? Squash(r.Description) : null,
                showPrice ? $"LKR {r.SellingPrice:N2}" + (r.Unit is "L" ? " / L" : "") : null,
                string.IsNullOrWhiteSpace(app.Shop.Phone) ? null : $"Tel: {app.Shop.Phone.Trim()}"))
            .ToList();

        return request.Size switch
        {
            "38x25" => ThermalLabels(labels, 38, 25, small: true),
            // 10 x 10 per page, different products together, using the copies sent by the page
            "a4" or "a4grid100" => RenderA4Grid100Pdf(labels.Select(l =>
                new A4Grid100Label(l.Name, l.Description, l.Attributes, l.Price, l.Phone))),
            "a4square" => A4SquareSheet(labels),
            "a4compact" => A4Sheet(labels, compact: true),
            _ => ThermalLabels(labels, 50, 30, small: false)
        };
    }

    // One line of text: the description may hold line breaks
    private static string Squash(string text) => string.Join(" ", text.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    private record Label(string Name, string Sku, string Attributes, string? Description, string? Price, string? Phone);

    public record A4Grid100Label(string Dimensions, string? ProductName, string? Attributes, string? Price, string? Phone = null);

    private const string CycMartPhone = "0712653502";
    private const string PhoneIconSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 24 24">
          <path fill="#12306B" d="M6.62 10.79a15.05 15.05 0 0 0 6.59 6.59l2.2-2.2a1 1 0 0 1 1.01-.24c1.12.37 2.33.57 3.58.57a1 1 0 0 1 1 1V20a1 1 0 0 1-1 1C10.61 21 3 13.39 3 4a1 1 0 0 1 1-1h3.5a1 1 0 0 1 1 1c0 1.25.2 2.46.57 3.58a1 1 0 0 1-.25 1.01l-2.2 2.2z"/>
        </svg>
        """;

    private static byte[] ThermalLabels(List<Label> labels, float widthMm, float heightMm, bool small) =>
        Document.Create(doc =>
        {
            foreach (var label in labels)
                doc.Page(page =>
                {
                    page.Size(widthMm, heightMm, QuestPDF.Infrastructure.Unit.Millimetre);
                    page.Margin(1.5f, QuestPDF.Infrastructure.Unit.Millimetre);
                    page.PageColor(Colors.White);
                    page.Content().Element(c => LabelContent(c, label, small));
                });
        }).GeneratePdf();

    private static byte[] A4Sheet(List<Label> labels, bool compact = false) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(compact ? 6 : 8, QuestPDF.Infrastructure.Unit.Millimetre);
            page.PageColor(Colors.White);
            page.Content().Table(table =>
            {
                table.ColumnsDefinition(c => { c.RelativeColumn(); c.RelativeColumn(); c.RelativeColumn(); });
                foreach (var label in labels)
                {
                    if (compact)
                        table.Cell().Border(0.3f).BorderColor(Colors.Grey.Lighten1).Padding(1, QuestPDF.Infrastructure.Unit.Millimetre)
                            .Height(23.5f, QuestPDF.Infrastructure.Unit.Millimetre).Element(c => LabelContent(c, label, small: false, compact: true));
                    else
                        table.Cell().Border(0.3f).BorderColor(Colors.Grey.Lighten1).Padding(2, QuestPDF.Infrastructure.Unit.Millimetre)
                            .Height(31, QuestPDF.Infrastructure.Unit.Millimetre).Element(c => LabelContent(c, label, small: false));
                }
            });
        })).GeneratePdf();

    // A4 portrait, 10 x 10, 4 mm page margin, 1 mm gap between labels
    public static byte[] RenderA4Grid100Pdf(IEnumerable<A4Grid100Label> labels) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(4, QuestPDF.Infrastructure.Unit.Millimetre);
            page.PageColor(Colors.White);
            page.Content().Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    for (var column = 0; column < 10; column++) c.RelativeColumn();
                });
                foreach (var label in labels)
                    table.Cell().ShowEntire()
                        .Padding(0.5f, QuestPDF.Infrastructure.Unit.Millimetre)
                        .Height(27.8f, QuestPDF.Infrastructure.Unit.Millimetre)
                        .Border(0.3f).BorderColor("#999999")
                        .PaddingHorizontal(0.8f, QuestPDF.Infrastructure.Unit.Millimetre)
                        .PaddingVertical(0.6f, QuestPDF.Infrastructure.Unit.Millimetre)
                        .Element(c => A4Grid100LabelContent(c, label));
            });
        })).GeneratePdf();

    // Rounded price box. The 176 x 43 view box matches the 17.6 x 4.3 mm space.
    private const string PriceBoxSvg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 176 43">
          <rect width="176" height="43" rx="8" fill="#10275C"/>
        </svg>
        """;

    private static void A4Grid100LabelContent(IContainer container, A4Grid100Label label) =>
        container.Column(col =>
        {
            var headline = label.Dimensions;
            var reference = (string?)null;
            var name = label.ProductName;
            // "Sakura air filter SA-143 (A-1117)" shows SA-143 large, then (A-1117), then the name
            var match = System.Text.RegularExpressions.Regex.Match(headline, @"^(.+?)\s+(\S*\d\S*)\s+(\([^)]+\))$");
            if (match.Success)
            {
                name = match.Groups[1].Value;
                headline = match.Groups[2].Value;
                reference = match.Groups[3].Value;
            }

            col.Item().AlignCenter().Width(7, QuestPDF.Infrastructure.Unit.Millimetre)
                .Height(6, QuestPDF.Infrastructure.Unit.Millimetre).Image(PdfBrand.Mark).FitArea();
            col.Item().AlignCenter()
                .Text("JAYASHAN").FontSize(8.8f).Bold().FontColor(PdfBrand.NavyDeep).LineHeight(1.0f);
            col.Item().Background(PdfBrand.NavyDeep)
                .PaddingVertical(0.2f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter()
                .Text("OIL MART & MOTORS").FontSize(4.3f).Bold().FontColor(PdfBrand.Amber).LineHeight(1.0f);
            col.Item().PaddingTop(0.4f, QuestPDF.Infrastructure.Unit.Millimetre)
                .Height(0.25f, QuestPDF.Infrastructure.Unit.Millimetre).Background(PdfBrand.Amber);

            col.Item().ExtendVertical().AlignMiddle().ScaleToFit().Column(mid =>
            {
                // Longer sizes get a smaller font
                mid.Item().AlignCenter().Text(headline)
                    .FontSize(Math.Clamp(80f / Math.Max(headline.Length, 1), 5f, 10f))
                    .Bold().FontColor(PdfBrand.NavyDeep).LineHeight(1.0f);
                if (reference is not null)
                    mid.Item().AlignCenter().Text(reference)
                        .FontSize(5.6f).Bold().FontColor(PdfBrand.NavyDeep).LineHeight(1.0f);
                if (!string.IsNullOrWhiteSpace(name))
                    mid.Item().AlignCenter().Text(name)
                        .FontSize(5.4f).Bold().FontColor(PdfBrand.NavyDeep).LineHeight(1.0f).ClampLines(2);
                if (!string.IsNullOrWhiteSpace(label.Attributes))
                    mid.Item().AlignCenter().Text(label.Attributes)
                        .FontSize(4).FontColor(PdfBrand.Navy).LineHeight(1.0f).ClampLines(1);
            });

            col.Item().AlignCenter().Row(row =>
            {
                row.AutoItem().AlignMiddle().Width(1.4f, QuestPDF.Infrastructure.Unit.Millimetre)
                    .Height(1.4f, QuestPDF.Infrastructure.Unit.Millimetre).Svg(PhoneIconSvg);
                row.AutoItem().PaddingLeft(0.3f, QuestPDF.Infrastructure.Unit.Millimetre).AlignMiddle()
                    .Text(label.Phone?.Replace("Tel: ", "") ?? CycMartPhone)
                    .FontSize(4.8f).Bold().FontColor(PdfBrand.NavyDeep).LineHeight(1.0f);
            });

            if (!string.IsNullOrWhiteSpace(label.Price))
                col.Item().PaddingTop(0.3f, QuestPDF.Infrastructure.Unit.Millimetre)
                    .Height(4.3f, QuestPDF.Infrastructure.Unit.Millimetre).Layers(layers =>
                    {
                        layers.Layer().Svg(PriceBoxSvg);
                        layers.PrimaryLayer().AlignCenter().AlignMiddle().Text(label.Price)
                            .FontSize(Math.Min(7.4f, 86f / label.Price.Length))
                            .Bold().FontColor(Colors.White).LineHeight(1.0f);
                    });
        });

    private static byte[] A4SquareSheet(List<Label> labels) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(PageSizes.A4);
            page.Margin(5, QuestPDF.Infrastructure.Unit.Millimetre);
            page.PageColor(Colors.White);
            page.Content().PaddingVertical(33.5f, QuestPDF.Infrastructure.Unit.Millimetre).Table(table =>
            {
                table.ColumnsDefinition(c =>
                {
                    for (var column = 0; column < 10; column++) c.RelativeColumn();
                });
                foreach (var label in labels)
                    table.Cell().Border(0.35f).BorderColor(Colors.Grey.Lighten1)
                        .Padding(0.5f, QuestPDF.Infrastructure.Unit.Millimetre)
                        .Height(19, QuestPDF.Infrastructure.Unit.Millimetre)
                        .Element(c => TinySquareLabelContent(c, label));
            });
        })).GeneratePdf();

    private static void TinySquareLabelContent(IContainer container, Label label) =>
        container.Column(col =>
        {
            col.Item().AlignCenter().Width(18, QuestPDF.Infrastructure.Unit.Millimetre)
                .Height(4.2f, QuestPDF.Infrastructure.Unit.Millimetre).Image(PdfBrand.Logo).FitArea();
            col.Item().PaddingTop(0.25f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter()
                .Text(label.Name).FontSize(4.3f).Bold().FontColor(PdfBrand.NavyDeep).ClampLines(2);
            if (!string.IsNullOrWhiteSpace(label.Sku))
                col.Item().PaddingTop(0.15f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter()
                    .Text($"Code: {label.Sku}").FontSize(2.5f).FontColor(PdfBrand.Muted).ClampLines(1);
            if (label.Description is not null)
                col.Item().PaddingTop(0.2f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter()
                    .Text(label.Description).FontSize(3.1f).FontColor(PdfBrand.Ink).ClampLines(2);
            if (!string.IsNullOrWhiteSpace(label.Attributes))
                col.Item().PaddingTop(0.15f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter()
                    .Text(label.Attributes).FontSize(2.5f).FontColor(PdfBrand.Navy).ClampLines(1);

            col.Item().PaddingTop(0.2f, QuestPDF.Infrastructure.Unit.Millimetre).Height(0.25f).Background(PdfBrand.Amber);
            col.Item().PaddingTop(0.25f, QuestPDF.Infrastructure.Unit.Millimetre).AlignCenter().Row(row =>
            {
                if (label.Phone is not null)
                    row.AutoItem().Text(label.Phone).FontSize(2.8f).Bold().FontColor(PdfBrand.Navy);
            });
            col.Item().ExtendVertical();
            if (label.Price is not null)
                col.Item().PaddingTop(0.25f, QuestPDF.Infrastructure.Unit.Millimetre)
                    .Border(0.4f).BorderColor(PdfBrand.Amber).Background(PdfBrand.NavyDeep)
                    .PaddingHorizontal(0.3f, QuestPDF.Infrastructure.Unit.Millimetre)
                    .PaddingVertical(0.2f, QuestPDF.Infrastructure.Unit.Millimetre)
                    .Row(row =>
                    {
                        row.AutoItem().AlignMiddle().Text("LKR").FontSize(2.5f).Bold().FontColor(PdfBrand.Amber);
                        row.RelativeItem().AlignRight().AlignMiddle().Text(label.Price.Replace("LKR ", ""))
                            .FontSize(4.2f).Bold().FontColor(Colors.White);
                    });
        });

    // Logo and price across the top, then the name, the description (e.g. the vehicles a spare part fits) and the SKU
    private static void LabelContent(IContainer container, Label label, bool small, bool compact = false) =>
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.ConstantItem(small ? 15 : compact ? 29 : 22, QuestPDF.Infrastructure.Unit.Millimetre).AlignLeft().AlignMiddle()
                    .Height(small ? 4.2f : compact ? 8 : 6, QuestPDF.Infrastructure.Unit.Millimetre).Image(PdfBrand.Logo).FitArea();
                if (label.Price is not null)
                {
                    var price = row.RelativeItem().AlignMiddle();
                    (compact ? price.AlignLeft() : price.AlignRight()).Text(label.Price)
                        .FontSize(small ? 7.5f : compact ? 10 : 9.5f).Bold().FontColor(PdfBrand.NavyDeep);
                }
            });
            if (!compact)
                col.Item().PaddingTop(0.6f, QuestPDF.Infrastructure.Unit.Millimetre).Height(0.5f).Background(PdfBrand.Amber);
            col.Item().PaddingTop(0.8f, QuestPDF.Infrastructure.Unit.Millimetre).Text(label.Name).FontSize(small ? 6 : 7).Bold().FontColor(PdfBrand.Ink).ClampLines(small ? 1 : 2);
            if (!string.IsNullOrEmpty(label.Attributes))
                col.Item().Text(label.Attributes).FontSize(small ? 5 : 5.5f).FontColor(PdfBrand.Navy).ClampLines(1);
            if (label.Description is not null)
                col.Item().Text(t =>
                {
                    t.DefaultTextStyle(x => x.FontSize(small ? 4.8f : 5.3f).FontColor(PdfBrand.Ink).LineHeight(1.05f));
                    t.ClampLines(small ? 3 : compact ? 2 : 5);
                    // "Fits:" (vehicle compatibility added at registration) stands out
                    if (label.Description.StartsWith("Fits:", StringComparison.OrdinalIgnoreCase))
                    {
                        t.Span("Fits:").Bold().FontColor(PdfBrand.Navy);
                        t.Span(label.Description[5..]);
                    }
                    else t.Span(label.Description);
                });
            // Keep the phone beside the part number on compact labels; standard labels retain the bottom footer.
            if (compact)
                col.Item().PaddingTop(0.4f, QuestPDF.Infrastructure.Unit.Millimetre).Row(row =>
                {
                    row.RelativeItem().Text(label.Sku).FontSize(5).FontColor(PdfBrand.Muted);
                    if (label.Phone is not null)
                        row.AutoItem().Text(label.Phone).FontSize(5.8f).Bold().FontColor(PdfBrand.Navy);
                });
            else
                col.Item().ExtendVertical().AlignBottom().Row(row =>
                {
                    row.RelativeItem().AlignBottom().Text(label.Sku).FontSize(small ? 4.5f : 5).FontColor(PdfBrand.Muted);
                    if (label.Phone is not null)
                        row.AutoItem().AlignBottom().Text(label.Phone).FontSize(small ? 5 : 5.8f).Bold().FontColor(PdfBrand.Navy);
                });
        });
}