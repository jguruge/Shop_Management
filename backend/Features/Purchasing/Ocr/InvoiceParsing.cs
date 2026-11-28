using System.Globalization;
using System.Text.RegularExpressions;

namespace ShopManagement.Api.Features.Purchasing.Ocr;

public record ParsedDate(DateOnly? Value, bool Ambiguous, string? Note);

// Pure parsing helpers for OCR post-processing; no database access, so they are easy to unit test
public static partial class InvoiceParsing
{
    private static readonly string[] WrittenFormats =
    [
        "MMMM d, yyyy", "MMMM dd, yyyy", "MMM d, yyyy", "MMM dd, yyyy", "d MMMM yyyy", "dd MMMM yyyy",
        "d MMM yyyy", "dd MMM yyyy", "d-MMM-yyyy", "dd-MMM-yyyy", "d-MMM-yy", "dd-MMM-yy", "MMMM d yyyy"
    ];

    // FR-OCR-40: interpret a printed date using the supplier's format, other dates on the invoice and today
    public static ParsedDate ParseDate(string? text, string supplierFormat, IReadOnlyList<DateOnly> anchors, DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(text)) return new ParsedDate(null, false, null);
        var raw = text.Trim();

        if (raw.Any(char.IsLetter))
        {
            var cleaned = OrdinalSuffix().Replace(raw, "$1");
            foreach (var f in WrittenFormats)
                if (DateTime.TryParseExact(cleaned, f, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var dt))
                    return new ParsedDate(DateOnly.FromDateTime(dt), false, null);
            return DateTime.TryParse(cleaned, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var any)
                ? new ParsedDate(DateOnly.FromDateTime(any), false, null)
                : new ParsedDate(null, false, $"Could not read the date '{raw}'.");
        }

        var parts = DateSeparators().Split(raw).Where(p => p.Length > 0).ToArray();
        if (parts.Length != 3 || !parts.All(p => p.All(char.IsDigit)))
            return new ParsedDate(null, false, $"Could not read the date '{raw}'.");

        var n = parts.Select(int.Parse).ToArray();
        if (parts[0].Length == 4) return Make(n[0], n[1], n[2]) is { } iso ? new ParsedDate(iso, false, null) : Bad(raw);

        var year = n[2] < 100 ? 2000 + n[2] : n[2];
        var dayFirst = Make(year, n[1], n[0]);
        var monthFirst = Make(year, n[0], n[1]);
        var supplierIsMonthFirst = supplierFormat.StartsWith("MM", StringComparison.Ordinal);

        if (dayFirst is null && monthFirst is null) return Bad(raw);
        if (dayFirst is null) return new ParsedDate(monthFirst, false, null);
        if (monthFirst is null) return new ParsedDate(dayFirst, false, null);
        if (dayFirst == monthFirst) return new ParsedDate(dayFirst, false, null);

        // Both readings are valid dates: use another date printed on the invoice to decide
        foreach (var anchor in anchors)
        {
            if (anchor == dayFirst) return new ParsedDate(dayFirst, false, null);
            if (anchor == monthFirst) return new ParsedDate(monthFirst, false, null);
        }

        var preferred = supplierIsMonthFirst ? monthFirst.Value : dayFirst.Value;
        var other = supplierIsMonthFirst ? dayFirst.Value : monthFirst.Value;
        // An invoice date far in the future is almost certainly the wrong reading
        if (preferred > today.AddDays(2) && other <= today.AddDays(2)) (preferred, other) = (other, preferred);

        return new ParsedDate(preferred, true,
            $"'{raw}' could be {preferred:dd MMM yyyy} or {other:dd MMM yyyy}; using {preferred:dd MMM yyyy} ({supplierFormat}). Please check.");
    }

    private static ParsedDate Bad(string raw) => new(null, false, $"'{raw}' is not a valid date.");

    private static DateOnly? Make(int y, int m, int d) =>
        m is >= 1 and <= 12 && y is > 1990 and < 2200 && d >= 1 && d <= DateTime.DaysInMonth(y, m) ? new DateOnly(y, m, d) : null;

    private static readonly Dictionary<string, long> Small = new(StringComparer.OrdinalIgnoreCase)
    {
        ["zero"] = 0, ["one"] = 1, ["two"] = 2, ["three"] = 3, ["four"] = 4, ["five"] = 5, ["six"] = 6, ["seven"] = 7,
        ["eight"] = 8, ["nine"] = 9, ["ten"] = 10, ["eleven"] = 11, ["twelve"] = 12, ["thirteen"] = 13, ["fourteen"] = 14,
        ["fifteen"] = 15, ["sixteen"] = 16, ["seventeen"] = 17, ["eighteen"] = 18, ["nineteen"] = 19, ["twenty"] = 20,
        ["thirty"] = 30, ["forty"] = 40, ["fourty"] = 40, ["fifty"] = 50, ["sixty"] = 60, ["seventy"] = 70, ["eighty"] = 80, ["ninety"] = 90
    };

    private static readonly Dictionary<string, long> Scales = new(StringComparer.OrdinalIgnoreCase)
    {
        ["thousand"] = 1_000, ["lakh"] = 100_000, ["lakhs"] = 100_000, ["lac"] = 100_000, ["million"] = 1_000_000,
        ["crore"] = 10_000_000, ["crores"] = 10_000_000, ["billion"] = 1_000_000_000
    };

    // FR-OCR-17: "TWO HUNDRED NINETY ONE THOUSAND ONLY" -> 291000; "... AND CENTS FIFTY" -> .50
    public static decimal? WordsToAmount(string? words)
    {
        if (string.IsNullOrWhiteSpace(words)) return null;
        var text = NonLetters().Replace(words.ToLowerInvariant(), " ");
        var centsIndex = text.IndexOf(" cents ", StringComparison.Ordinal);
        string rupees = text, cents = "";
        if (centsIndex >= 0) { rupees = text[..centsIndex]; cents = text[(centsIndex + 7)..]; }

        var r = Parse(rupees);
        if (r is null) return null;
        var c = cents.Length > 0 ? Parse(cents) ?? 0 : 0;
        return r.Value + c / 100m;

        static long? Parse(string s)
        {
            long total = 0, current = 0;
            var any = false;
            foreach (var word in s.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                if (word is "and" or "only" or "rupees" or "rupee" or "rs" or "lkr" or "sri" or "lankan" or "cent") continue;
                if (Small.TryGetValue(word, out var v)) { current += v; any = true; }
                else if (word == "hundred") { current = (current == 0 ? 1 : current) * 100; any = true; }
                else if (Scales.TryGetValue(word, out var scale)) { total += (current == 0 ? 1 : current) * scale; current = 0; any = true; }
                else return null;
            }
            return any ? total + current : null;
        }
    }

    // Pack size in a lubricant description, e.g. "Lanka Super DS SAE 15W-40 (210LM)" -> 210
    public static decimal? LitresInDescription(string? description)
    {
        if (string.IsNullOrEmpty(description)) return null;
        var m = LitreToken().Match(description);
        return m.Success && decimal.TryParse(m.Groups[1].Value, NumberStyles.Number, CultureInfo.InvariantCulture, out var l) && l > 0 ? l : null;
    }

    public static string PackUnitName(string? code) => code?.Trim().ToUpperInvariant() switch
    {
        "DR" or "DRM" => "Drum",
        "CN" or "CAN" => "Can",
        "BT" or "BTL" => "Bottle",
        "PL" or "PAIL" => "Pail",
        "CT" or "CTN" => "Carton",
        "BX" or "BOX" => "Box",
        "PC" or "PCS" or "NOS" or "EA" => "Piece",
        null or "" => "",
        var other => other
    };

    // Word-overlap similarity for suggesting products from a printed description (0..1)
    public static double Similarity(string a, string b)
    {
        var ta = Tokens(a);
        var tb = Tokens(b);
        if (ta.Count == 0 || tb.Count == 0) return 0;
        return (double)ta.Intersect(tb).Count() / ta.Union(tb).Count();
    }

    public static HashSet<string> Tokens(string s) =>
        TokenSplit().Split(PackCode().Replace(s.ToUpperInvariant(), " "))
            .Where(t => t.Length > 1 || (t.Length == 1 && char.IsDigit(t[0])))
            .Where(t => t is not "SAE" and not "THE" and not "FOR").ToHashSet();

    public static string Digits(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());

    public static string Squash(string? s) => new((s ?? "").ToUpperInvariant().Where(char.IsLetterOrDigit).ToArray());

    [GeneratedRegex(@"[/\-.\s]+")] private static partial Regex DateSeparators();
    [GeneratedRegex(@"(\d+)(st|nd|rd|th)\b", RegexOptions.IgnoreCase)] private static partial Regex OrdinalSuffix();
    [GeneratedRegex("[^a-z]+")] private static partial Regex NonLetters();
    [GeneratedRegex(@"(\d+(?:\.\d+)?)\s*(?:L|LT|LTR|LTRS|LITRE|LITRES|LM)\b", RegexOptions.IgnoreCase)] private static partial Regex LitreToken();
    [GeneratedRegex(@"\(\s*\d+\s*L[A-Z]*\s*\)")] private static partial Regex PackCode();
    [GeneratedRegex(@"[^A-Z0-9]+")] private static partial Regex TokenSplit();
}
