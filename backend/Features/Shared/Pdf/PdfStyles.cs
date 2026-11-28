using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Shared.Pdf;

// Colours and logo taken from the shop's logo, shared by every bill, receipt and report
public static class PdfBrand
{
    public const string NavyDeep = "#0B1A3A";
    public const string Navy = "#12306B";
    public const string Amber = "#F2B92B";
    public const string AmberSoft = "#FDF3D7";
    public const string Ink = "#1B1F2A";
    public const string Muted = "#5B6475";
    public const string Line = "#D9DEE8";
    public const string Zebra = "#F5F7FB";
    public const string Danger = "#B42318";

    public static byte[] Logo => Load("logo.png");
    public static byte[] Mark => Load("logo-mark.png");
    public static byte[] Wordmark => Load("logo-wordmark.png");
    // "PAID — Thank you" stamp, already faded, printed behind fully paid bills
    public static byte[] PaidStamp => Load("paid-stamp-faint.png");

    private static readonly Dictionary<string, byte[]> Cache = [];

    private static byte[] Load(string name)
    {
        lock (Cache)
        {
            if (Cache.TryGetValue(name, out var bytes)) return bytes;
            using var stream = typeof(PdfBrand).Assembly.GetManifestResourceStream($"Branding.{name}")
                               ?? throw new InvalidOperationException($"Branding image {name} is missing from the build.");
            using var ms = new MemoryStream();
            stream.CopyTo(ms);
            return Cache[name] = ms.ToArray();
        }
    }
}

public record PdfColumn(string Label, bool Numeric = false);

public record PdfReport
{
    public required string Title { get; init; }
    public string? Subtitle { get; init; }
    // e.g. "R-04"
    public string? Reference { get; init; }
    public required IReadOnlyList<PdfColumn> Columns { get; init; }
    public required IReadOnlyList<IReadOnlyList<string>> Rows { get; init; }
    public IReadOnlyList<string>? TotalRow { get; init; }
    // Headline figures shown above the table
    public IReadOnlyList<(string Label, string Value)> Summary { get; init; } = [];
    public IReadOnlyList<(string Label, string Value)> Filters { get; init; } = [];
    public string? PreparedBy { get; init; }
    public bool Landscape { get; init; }
}

public static class PdfStyles
{
    public static string Money(decimal value) => value.ToString("N2");

    // Logo, wordmark and contact details, with the navy/amber rule underneath
    public static void LetterHead(IContainer container, ShopProfile shop, bool compact = false) =>
        container.Column(col =>
        {
            col.Item().Row(row =>
            {
                row.ConstantItem(58).Height(58).Image(PdfBrand.Mark).FitArea();
                row.ConstantItem(8);
                row.RelativeItem().AlignMiddle().Height(46).AlignLeft().Image(PdfBrand.Wordmark).FitArea();
                row.ConstantItem(8);
                row.ConstantItem(compact ? 120 : 170).AlignMiddle().AlignRight().Column(c =>
                {
                    c.Item().AlignRight().Text(shop.Name).FontSize(10).Bold().FontColor(PdfBrand.NavyDeep);
                    if (!string.IsNullOrEmpty(shop.Address)) c.Item().AlignRight().Text(shop.Address).FontSize(7.5f).FontColor(PdfBrand.Muted);
                    if (!string.IsNullOrEmpty(shop.Phone)) c.Item().AlignRight().Text($"Tel: {shop.Phone}").FontSize(7.5f).FontColor(PdfBrand.Muted);
                    if (!string.IsNullOrEmpty(shop.Email)) c.Item().AlignRight().Text(shop.Email).FontSize(7.5f).FontColor(PdfBrand.Muted);
                    if (!string.IsNullOrEmpty(shop.VatNo)) c.Item().AlignRight().Text($"VAT No: {shop.VatNo}").FontSize(7.5f).FontColor(PdfBrand.Muted);
                });
            });
            col.Item().PaddingTop(6).Height(2.5f).Background(PdfBrand.Navy);
            col.Item().Height(1.5f).Background(PdfBrand.Amber);
        });

    public static void Footer(IContainer container, ShopProfile shop, string? note = null) =>
        container.Column(col =>
        {
            col.Item().Height(0.8f).Background(PdfBrand.Line);
            col.Item().PaddingTop(4).Row(r =>
            {
                r.RelativeItem().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(7).FontColor(PdfBrand.Muted));
                    t.Span(shop.Name).Bold().FontColor(PdfBrand.Navy);
                    if (!string.IsNullOrEmpty(shop.Phone)) t.Span($"  ·  {shop.Phone}");
                    if (note is not null) t.Span($"  ·  {note}");
                });
                r.ConstantItem(90).AlignRight().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(7).FontColor(PdfBrand.Muted));
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" of ");
                    t.TotalPages();
                });
            });
        });

    // Branded A4 table report used by reports and statements
    public static byte[] Report(ShopProfile shop, PdfReport r) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(r.Landscape ? PageSizes.A4.Landscape() : PageSizes.A4);
            page.Margin(12, Unit.Millimetre);
            page.PageColor(Colors.White);
            page.DefaultTextStyle(t => t.FontSize(8).FontColor(PdfBrand.Ink));

            page.Header().Column(col =>
            {
                col.Item().Element(c => LetterHead(c, shop));
                col.Item().PaddingTop(10).Row(row =>
                {
                    row.RelativeItem().Column(c =>
                    {
                        c.Item().Text(r.Title).FontSize(16).Bold().FontColor(PdfBrand.NavyDeep);
                        if (r.Subtitle is not null) c.Item().PaddingTop(1).Text(r.Subtitle).FontSize(9).FontColor(PdfBrand.Muted);
                    });
                    row.ConstantItem(170).AlignRight().AlignBottom().Column(c =>
                    {
                        if (r.Reference is not null)
                            c.Item().AlignRight().Background(PdfBrand.Navy).PaddingVertical(2).PaddingHorizontal(6)
                                .Text(r.Reference).FontSize(7.5f).Bold().FontColor(Colors.White);
                        c.Item().PaddingTop(3).AlignRight().Text($"Generated {ShopClock.LocalNow:dd MMM yyyy, HH:mm}").FontSize(7).FontColor(PdfBrand.Muted);
                        if (r.PreparedBy is not null) c.Item().AlignRight().Text($"Prepared by {r.PreparedBy}").FontSize(7).FontColor(PdfBrand.Muted);
                    });
                });
                if (r.Filters.Count > 0)
                    col.Item().PaddingTop(6).Background(PdfBrand.Zebra).BorderLeft(2).BorderColor(PdfBrand.Amber).PaddingVertical(4).PaddingHorizontal(6)
                        .Text(t =>
                        {
                            t.DefaultTextStyle(s => s.FontSize(7.5f));
                            t.Span("Filters  ").Bold().FontColor(PdfBrand.Navy);
                            for (var i = 0; i < r.Filters.Count; i++)
                            {
                                if (i > 0) t.Span("   ·   ").FontColor(PdfBrand.Muted);
                                t.Span($"{r.Filters[i].Label}: ").FontColor(PdfBrand.Muted);
                                t.Span(r.Filters[i].Value).SemiBold();
                            }
                        });
                col.Item().Height(8);
            });

            page.Content().Column(col =>
            {
                if (r.Summary.Count > 0)
                {
                    col.Item().PaddingBottom(10).Row(row =>
                    {
                        for (var i = 0; i < r.Summary.Count; i++)
                        {
                            if (i > 0) row.ConstantItem(6);
                            var (label, value) = r.Summary[i];
                            row.RelativeItem().Border(0.8f).BorderColor(PdfBrand.Line).Column(c =>
                            {
                                c.Item().Height(2.5f).Background(i == 0 ? PdfBrand.Amber : PdfBrand.Navy);
                                c.Item().PaddingHorizontal(7).PaddingTop(5).Text(label.ToUpperInvariant()).FontSize(6.5f).LetterSpacing(0.06f).FontColor(PdfBrand.Muted);
                                c.Item().PaddingHorizontal(7).PaddingBottom(6).Text(value).FontSize(12).Bold().FontColor(PdfBrand.NavyDeep);
                            });
                        }
                    });
                }

                if (r.Rows.Count == 0)
                {
                    col.Item().Border(0.8f).BorderColor(PdfBrand.Line).Padding(18).AlignCenter()
                        .Text("No records match the selected filters.").FontColor(PdfBrand.Muted);
                    return;
                }

                var weights = ColumnWeights(r);
                col.Item().Table(table =>
                {
                    table.ColumnsDefinition(c => { foreach (var w in weights) c.RelativeColumn(w); });
                    table.Header(h =>
                    {
                        foreach (var column in r.Columns)
                        {
                            var cell = h.Cell().Background(PdfBrand.Navy).PaddingVertical(5).PaddingHorizontal(4);
                            (column.Numeric ? cell.AlignRight() : cell.AlignLeft()).Text(column.Label).FontSize(7.5f).Bold().FontColor(Colors.White);
                        }
                    });
                    for (var i = 0; i < r.Rows.Count; i++)
                    {
                        var row = r.Rows[i];
                        var background = i % 2 == 1 ? PdfBrand.Zebra : "#FFFFFF";
                        for (var c = 0; c < r.Columns.Count; c++)
                        {
                            var cell = table.Cell().Background(background).BorderBottom(0.4f).BorderColor(PdfBrand.Line).PaddingVertical(3.5f).PaddingHorizontal(4);
                            var text = c < row.Count ? row[c] : "";
                            (r.Columns[c].Numeric ? cell.AlignRight() : cell.AlignLeft()).Text(text);
                        }
                    }
                    if (r.TotalRow is not null)
                        for (var c = 0; c < r.Columns.Count; c++)
                        {
                            var cell = table.Cell().Background(PdfBrand.AmberSoft).BorderTop(1).BorderColor(PdfBrand.Amber).PaddingVertical(4.5f).PaddingHorizontal(4);
                            var text = c < r.TotalRow.Count ? r.TotalRow[c] : "";
                            (r.Columns[c].Numeric ? cell.AlignRight() : cell.AlignLeft()).Text(text).Bold().FontColor(PdfBrand.NavyDeep);
                        }
                });
                col.Item().PaddingTop(4).AlignRight().Text($"{r.Rows.Count} record{(r.Rows.Count == 1 ? "" : "s")}").FontSize(7).FontColor(PdfBrand.Muted);
            });

            page.Footer().Element(c => Footer(c, shop, "Computer-generated report"));
        })).GeneratePdf();

    // Wider columns for longer content, within sensible limits
    private static float[] ColumnWeights(PdfReport r) =>
        r.Columns.Select((c, i) =>
        {
            var longest = r.Rows.Take(200).Select(row => i < row.Count ? row[i].Length : 0).DefaultIfEmpty(0).Max();
            var size = Math.Max(c.Label.Length * 0.8f, longest);
            return Math.Clamp(size, c.Numeric ? 6f : 5f, 32f);
        }).ToArray();
}
