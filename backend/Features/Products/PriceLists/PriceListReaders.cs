using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ShopManagement.Api.Domain;
using UglyToad.PdfPig;

namespace ShopManagement.Api.Features.Products.PriceLists;

// One filter line read from a maker's price list
public record PriceListRow(FilterKind Kind, string Make, string PartNo, string? MakerNo, string? CrossRef, string Applications, decimal? Price);

public record PriceListReadResult(string Reader, string? EditionDate, IReadOnlyList<PriceListRow> Rows);

public interface IPriceListReader
{
    string Name { get; }
    Task<PriceListReadResult> ReadAsync(byte[] pdf, CancellationToken ct);
}

// Built-in reader for the Sakura (Serendib International) list layout: Part No | Sakura No | Vehicle Applications | Price,
// grouped under filter-type and make headings. Works offline; other layouts need the AI agent.
public partial class SakuraPriceListReader : IPriceListReader
{
    public string Name => "Built-in Sakura reader";

    private static readonly (string Heading, FilterKind? Kind)[] Types =
    [
        ("POWER STEERING", FilterKind.Other), ("AIRCON FILTERS", FilterKind.Cabin), ("FUEL WATER SEPARATOR", FilterKind.FuelWater),
        ("HYDRAULIC FILTERS", FilterKind.Hydraulic), ("OIL FILTERS", FilterKind.Oil), ("FUEL FILTERS", FilterKind.Fuel),
        ("AIR FILTERS", FilterKind.Air), ("SAKURA RADIATOR COOLANT", null),
    ];

    private const string Code = @"[A-Z]{1,5}-[0-9][0-9A-Z]*(?:[-/][0-9A-Z]+)*(?: [GR])?";
    [GeneratedRegex(@"^\s*(?<part>" + Code + @")\s+(?:(?<maker>" + Code + @"|SFA-\d+SET|SFR-\d+[A-Z]+|SFO-\d+PS)\s+)?(?<rest>.*)$")]
    private static partial Regex RowRegex();
    [GeneratedRegex(@"^(\d{1,3}(?:,\d{3})*|-)$")]
    private static partial Regex PriceRegex();
    [GeneratedRegex(@"\s(\d{1,3},\d{3})$")]
    private static partial Regex GluedPriceRegex();
    [GeneratedRegex(@"^\(?[A-Z]{1,3}-?[0-9][0-9A-Z-]*\)?$|^\([A-Z]\)$")]
    private static partial Regex CrossRefRegex();
    [GeneratedRegex(@"\s{2,}")]
    private static partial Regex ColumnGap();
    [GeneratedRegex(@"SERENDIB|KOLONNAWA|Part No|SAKURA\s+SURE NO|Tel: 011|^\s*\d+ / \d+\s*$")]
    private static partial Regex Boilerplate();
    [GeneratedRegex(@"From\s+(\d{1,2}\s+[A-Z]+\s+\d{4})", RegexOptions.IgnoreCase)]
    private static partial Regex EditionRegex();

    public Task<PriceListReadResult> ReadAsync(byte[] pdf, CancellationToken ct)
    {
        var lines = TextLines(pdf);
        var edition = lines.Select(l => EditionRegex().Match(l)).FirstOrDefault(m => m.Success)?.Groups[1].Value;
        if (edition is not null) edition = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(edition.ToLowerInvariant()); // "25 April 2024"
        var rows = Parse(lines);
        return Task.FromResult(new PriceListReadResult(Name, edition, rows));
    }

    private sealed record TextRun(double Y, double Start, double End, string Text);

    // Rebuild the printed lines. Letters are first joined into runs in the order the PDF draws them, so text that
    // overlaps (a price wrapped under a long vehicle list) stays apart; runs on the same baseline then form a line,
    // and a run overlapping another one goes on its own line just below. A wide gap becomes a column break ("    ").
    public static List<string> TextLines(byte[] pdf)
    {
        var lines = new List<string>();
        using var document = PdfDocument.Open(pdf);
        foreach (var page in document.GetPages())
        {
            var runs = new List<TextRun>();
            var text = new StringBuilder();
            UglyToad.PdfPig.Content.Letter? first = null, previous = null;
            void Flush()
            {
                if (first is not null && previous is not null && text.Length > 0)
                    runs.Add(new TextRun(first.StartBaseLine.Y, first.StartBaseLine.X, previous.EndBaseLine.X, text.ToString()));
                text.Clear();
                first = previous = null;
            }
            foreach (var l in page.Letters)
            {
                if (string.IsNullOrWhiteSpace(l.Value)) continue;
                if (previous is not null)
                {
                    var sameLine = Math.Abs(l.StartBaseLine.Y - previous.StartBaseLine.Y) <= 1.5;
                    var gap = l.StartBaseLine.X - previous.EndBaseLine.X;
                    var size = Math.Max(previous.PointSize, 6);
                    if (!sameLine || gap < -0.5 || gap > size * 0.9) Flush();
                    else if (gap > size * 0.15) text.Append(' ');
                }
                first ??= l;
                text.Append(l.Value);
                previous = l;
            }
            Flush();

            var rows = new List<(double Y, List<TextRun> Runs)>();
            foreach (var run in runs.OrderByDescending(r => r.Y))
            {
                if (rows.Count > 0 && Math.Abs(rows[^1].Y - run.Y) <= 1.5) rows[^1].Runs.Add(run);
                else rows.Add((run.Y, [run]));
            }
            foreach (var (_, rowRuns) in rows)
            {
                var main = new List<TextRun>();
                var overflow = new List<TextRun>();
                foreach (var run in rowRuns.OrderBy(r => r.Start))
                    (main.Count > 0 && run.Start < main[^1].End - 1 ? overflow : main).Add(run);
                lines.Add(Compose(main));
                if (overflow.Count > 0) lines.Add(Compose(overflow));
            }
        }
        return lines;
    }

    private static string Compose(List<TextRun> runs)
    {
        var sb = new StringBuilder();
        if (runs.Count > 0 && runs[0].Start > 120) sb.Append(new string(' ', 30)); // centred headings
        for (var i = 0; i < runs.Count; i++)
        {
            if (i > 0) sb.Append("    ");
            sb.Append(runs[i].Text);
        }
        return sb.ToString();
    }

    public static List<PriceListRow> Parse(IEnumerable<string> lines)
    {
        var items = new List<(FilterKind Kind, string Make, string Part, string? Maker, string? Xref, string Apps, string? Price)>();
        FilterKind? kind = null;
        var skippingCoolant = false;
        string? make = null;
        var machinery = false;

        foreach (var raw in lines)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            if (Boilerplate().IsMatch(raw))
            {
                if (raw.Contains("SURE NO")) machinery = true;
                continue;
            }
            var s = raw.Trim();
            var row = RowRegex().Match(raw);
            var words = Regex.Replace(s, @"\s+", " ");

            var heading = Types.FirstOrDefault(t => words.StartsWith(t.Heading, StringComparison.Ordinal));
            if (heading.Heading is not null && !row.Success)
            {
                skippingCoolant = heading.Kind is null;
                kind = heading.Kind;
                var rest = kind == FilterKind.Other ? "" : words[heading.Heading.Length..].Trim();
                make = rest.Length > 0 ? rest : machinery ? "MACHINERY / INDUSTRIAL" : kind == FilterKind.Cabin ? "VARIOUS MAKES" : make;
                continue;
            }
            if (row.Success)
            {
                if (skippingCoolant || kind is null) continue;
                var parts = ColumnGap().Split(row.Groups["rest"].Value.Trim()).Where(p => p.Length > 0).ToList();
                string? price = null;
                if (parts.Count > 0 && PriceRegex().IsMatch(parts[^1])) { price = parts[^1]; parts.RemoveAt(parts.Count - 1); }
                else if (parts.Count > 0 && GluedPriceRegex().Match(parts[^1]) is { Success: true } g)
                {
                    price = g.Groups[1].Value;
                    parts[^1] = parts[^1][..g.Index].Trim();
                }
                string? xref = null;
                if (parts.Count > 1 && CrossRefRegex().IsMatch(parts[^1])) { xref = parts[^1].Trim('(', ')'); parts.RemoveAt(parts.Count - 1); }
                items.Add((kind.Value, make ?? "OTHER", row.Groups["part"].Value.Trim(), row.Groups["maker"].Success ? row.Groups["maker"].Value : null,
                    xref, string.Join(' ', parts).Trim(), price));
                continue;
            }
            if (!s.Any(char.IsDigit) && (s == s.ToUpperInvariant() || s.Contains(" / ")) && s.Length < 90)
            {
                if (!skippingCoolant) make = s;
                continue;
            }
            if (items.Count > 0 && kind is not null && !skippingCoolant)
            {
                var last = items[^1];
                var bits = ColumnGap().Split(s).Where(p => p.Length > 0).ToList();
                if (bits.Count == 1 && PriceRegex().IsMatch(bits[0]) && last.Price is null) last.Price = bits[0];
                else last.Apps = (last.Apps + " " + s).Trim();
                items[^1] = last;
            }
        }

        return items.Select(i => new PriceListRow(i.Kind, NiceMake(i.Make), i.Part, i.Maker, i.Xref, CleanApps(i.Apps),
            i.Price is null or "-" ? null : decimal.Parse(i.Price.Replace(",", ""), CultureInfo.InvariantCulture))).ToList();
    }

    private static string CleanApps(string s) => Regex.Replace(s, @"\s+", " ").Trim(' ', ',');

    // "ISUZU / HINO" → "Isuzu / Hino", keeping known spellings
    public static string NiceMake(string make)
    {
        var title = CultureInfo.InvariantCulture.TextInfo.ToTitleCase(Regex.Replace(make, @"\s+", " ").Trim().ToLowerInvariant());
        foreach (var (a, b) in new[] { ("Qq", "QQ"), ("Mg", "MG"), ("Ssangyong", "SsangYong"), ("Massyfurgusion", "Massey Ferguson"), ("Dong Feng", "Dongfeng") })
            title = Regex.Replace(title, $@"\b{a}\b", b);
        return title;
    }
}
