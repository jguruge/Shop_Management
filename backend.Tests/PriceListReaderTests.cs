using System.Text.Json;
using System.Text.Json.Serialization;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Products.PriceLists;
using Xunit.Abstractions;

namespace ShopManagement.Api.Tests;

// The built-in reader must read the Sakura PDF the same way as the list loaded at start-up (Data/Seed/*.json)
public class PriceListReaderTests(ITestOutputHelper output)
{
    private static string Root([System.Runtime.CompilerServices.CallerFilePath] string here = "") => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(here)!, ".."));

    private record SeedItem(FilterKind Kind, string Make, string PartNo, string? MakerNo, string? CrossRef, string Applications, decimal? Price);
    private record Seed(string Source, List<SeedItem> Items);

    [Fact]
    public async Task Sakura_pdf_matches_the_loaded_list()
    {
        var pdf = Path.Combine(Root(), "srs", "NEW SAKURA PRICE LIST 25 APRIL 2024-1.pdf");
        if (!File.Exists(pdf)) return; // the source PDF lives outside the API project

        var result = await new SakuraPriceListReader().ReadAsync(await File.ReadAllBytesAsync(pdf), default);
        var seed = JsonSerializer.Deserialize<Seed>(await File.ReadAllTextAsync(Path.Combine(Root(), "backend", "Data", "Seed", "sakura-filters-2024-04-25.json")),
            new JsonSerializerOptions(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } })!;

        var read = result.Rows.ToLookup(r => (r.Kind, r.PartNo, r.Make));
        var mismatches = new List<string>();
        foreach (var s in seed.Items)
        {
            var r = read[(s.Kind, s.PartNo, s.Make)].FirstOrDefault();
            if (r is null) { mismatches.Add($"missing {s.Kind} {s.PartNo} {s.Make}"); continue; }
            if (r.Price != s.Price) mismatches.Add($"{s.PartNo} price {r.Price} vs {s.Price}");
            if (r.MakerNo != s.MakerNo) mismatches.Add($"{s.PartNo} maker no {r.MakerNo} vs {s.MakerNo}");
        }
        foreach (var m in mismatches.Take(40)) output.WriteLine(m);
        output.WriteLine($"read {result.Rows.Count}, seed {seed.Items.Count}, edition {result.EditionDate}");

        Assert.Equal("25 April 2024", result.EditionDate);
        // Two rows are hand-corrected in the seed (SC-809, SA-898V) because the PDF interleaves their text
        Assert.Empty(mismatches);
        Assert.InRange(result.Rows.Count, seed.Items.Count - 2, seed.Items.Count + 2);
    }
}
