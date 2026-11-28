using System.Diagnostics;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Catalog.Services;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Storage;

namespace ShopManagement.Api.Features.Products.PriceLists;

public class PriceListQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();
    public ValueTask EnqueueAsync(int importId) => _channel.Writer.WriteAsync(importId);
    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

// Upload a new filter price list → read it (AI agent or built-in reader) → review the changes → apply them
public class PriceListImportService(
    AppDbContext db,
    IFileStorage storage,
    PriceListQueue queue,
    ClaudePriceListReader agent,
    SakuraPriceListReader builtIn,
    ILogger<PriceListImportService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public PriceListAgentInfo Info() => new(agent.IsConfigured, builtIn.Name);

    public async Task<IReadOnlyList<PriceListImportItem>> ListAsync(CancellationToken ct) =>
        (await db.PriceListImports.AsNoTracking().Where(i => !i.FileHash.StartsWith("seed:")).OrderByDescending(i => i.CreatedAt).Take(50)
            .Select(i => new { Import = i, By = db.Users.Where(u => u.Id == i.CreatedById).Select(u => u.FullName).FirstOrDefault() })
            .ToListAsync(ct))
        .Select(x => ToItem(x.Import, x.By)).ToList();

    public async Task<PriceListImportItem> UploadAsync(IFormFile file, string brand, string reader, CancellationToken ct)
    {
        if (!string.Equals(Path.GetExtension(file.FileName), ".pdf", StringComparison.OrdinalIgnoreCase))
            throw new BusinessRuleException("Upload the price list as a PDF file.");
        if (file.Length > 20 * 1024 * 1024) throw new BusinessRuleException("The file must be 20 MB or smaller.");
        if (reader is not ("auto" or "agent" or "builtin")) reader = "auto";
        if (reader == "agent" && !agent.IsConfigured)
            throw new BusinessRuleException("The AI agent is not set up. Add ANTHROPIC_API_KEY to backend/.env, or use the built-in reader.");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var hash = Convert.ToHexString(SHA256.HashData(buffer.ToArray()));
        var open = await db.PriceListImports.FirstOrDefaultAsync(i => i.FileHash == hash && (i.Status == PriceListImportStatus.Reading || i.Status == PriceListImportStatus.Ready), ct);
        if (open is not null) return ToItem(open, null); // same file already waiting for review

        buffer.Position = 0;
        var import = new PriceListImport
        {
            Brand = string.IsNullOrWhiteSpace(brand) ? "Sakura" : brand.Trim(),
            FileName = Path.GetFileName(file.FileName), StorageKey = await storage.SaveAsync(buffer, "price-lists", ".pdf", ct),
            FileHash = hash, ReaderChoice = reader
        };
        db.PriceListImports.Add(import);
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(import.Id);
        return ToItem(import, null);
    }

    public async Task RetryAsync(int id, CancellationToken ct)
    {
        var import = await Find(id, ct);
        if (import.Status != PriceListImportStatus.Failed) throw new BusinessRuleException("Only a failed upload can be read again.");
        import.Status = PriceListImportStatus.Reading;
        import.Error = null;
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(id);
    }

    // Background: read the PDF. "auto" uses the AI agent when it is set up and falls back to the built-in reader.
    public async Task ProcessAsync(int id, CancellationToken ct)
    {
        var import = await Find(id, ct);
        if (import.Status != PriceListImportStatus.Reading) return;
        await using var stream = await storage.OpenAsync(import.StorageKey, ct) ?? throw new InvalidOperationException("The uploaded file is missing.");
        using var buffer = new MemoryStream();
        await stream.CopyToAsync(buffer, ct);
        var pdf = buffer.ToArray();

        var watch = Stopwatch.StartNew();
        var notes = new List<string>();
        PriceListReadResult? result = null;
        if (import.ReaderChoice != "builtin" && agent.IsConfigured)
        {
            try { result = await agent.ReadAsync(pdf, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException && import.ReaderChoice == "auto")
            {
                logger.LogWarning(ex, "Price list agent failed for import {Id}; trying the built-in reader", id);
                notes.Add($"AI agent failed ({ex.Message}); read with the built-in reader instead.");
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Fail(import, ex.Message);
                await db.SaveChangesAsync(ct);
                return;
            }
        }
        if (result is null)
        {
            try { result = await builtIn.ReadAsync(pdf, ct); }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Fail(import, $"The PDF could not be read: {ex.Message}");
                await db.SaveChangesAsync(ct);
                return;
            }
        }

        if (result.Rows.Count == 0)
        {
            Fail(import, agent.IsConfigured
                ? "No filter lines were found in this PDF."
                : "No filter lines were found. This layout is not the Sakura one the built-in reader knows — add ANTHROPIC_API_KEY to backend/.env so the AI agent can read it.");
        }
        else
        {
            import.Status = PriceListImportStatus.Ready;
            import.Reader = result.Reader;
            import.Edition = result.EditionDate;
            import.RowsJson = JsonSerializer.Serialize(result.Rows, Json);
            import.RowCount = result.Rows.Count;
            import.Error = notes.Count > 0 ? string.Join(" ", notes) : null;
        }
        await db.SaveChangesAsync(ct);
        logger.LogInformation("Price list import {Id} read {Rows} rows with {Reader} in {Ms} ms", id, result.Rows.Count, result.Reader, watch.ElapsedMilliseconds);
    }

    public async Task<PriceListReview> ReviewAsync(int id, CancellationToken ct)
    {
        var import = await Find(id, ct);
        var by = await db.Users.Where(u => u.Id == import.CreatedById).Select(u => u.FullName).FirstOrDefaultAsync(ct);
        if (import.RowsJson is null)
            return new PriceListReview(ToItem(import, by), new PriceListSummary(0, 0, 0, 0, 0, 0, 0, 0), []);

        var (matches, missing) = await MatchAsync(import, ct);
        var catalogIds = matches.Where(m => m.Item is not null).Select(m => m.Item!.Id).Concat(missing.Select(m => m.Id)).ToList();
        var products = (await db.Products.AsNoTracking().Where(p => p.FilterCatalogItemId != null && catalogIds.Contains(p.FilterCatalogItemId.Value))
                .Select(p => new { CatalogId = p.FilterCatalogItemId!.Value, Product = new PriceListLinkedProduct(p.Id, p.Name, p.SellingPrice, p.MinSellingPrice) })
                .ToListAsync(ct))
            .ToLookup(x => x.CatalogId, x => x.Product);

        var rows = matches.Select(m =>
        {
            var old = m.Item;
            var change = old is null ? PriceListChange.New
                : old.ListPrice != m.Row.Price && m.Row.Price is not null && old.ListPrice is not null
                    ? (m.Row.Price > old.ListPrice ? PriceListChange.PriceUp : PriceListChange.PriceDown)
                : old.ListPrice != m.Row.Price || old.Applications != m.Row.Applications || old.MakerNo != m.Row.MakerNo
                    ? PriceListChange.DetailsChanged
                : PriceListChange.Same;
            decimal? percent = old?.ListPrice is > 0 && m.Row.Price is not null ? Math.Round((m.Row.Price.Value - old.ListPrice.Value) / old.ListPrice.Value * 100, 1) : null;
            return new PriceListReviewRow(change, m.Row.Kind, m.Row.Make, m.Row.PartNo, m.Row.MakerNo, m.Row.Applications, old?.ListPrice, m.Row.Price,
                percent, old is not null && old.Applications != m.Row.Applications ? old.Applications : null, old?.Id,
                old is null ? [] : products[old.Id].ToList());
        }).Concat(missing.Select(f => new PriceListReviewRow(PriceListChange.Missing, f.Kind, f.MakeGroup, f.PartNo, f.MakerNo, f.Applications,
            f.ListPrice, null, null, null, f.Id, products[f.Id].ToList())))
          .OrderBy(r => r.Change).ThenBy(r => r.Kind).ThenBy(r => r.Make).ThenBy(r => r.PartNo).ToList();

        var summary = new PriceListSummary(import.RowCount,
            rows.Count(r => r.Change == PriceListChange.PriceUp), rows.Count(r => r.Change == PriceListChange.PriceDown),
            rows.Count(r => r.Change == PriceListChange.Same), rows.Count(r => r.Change == PriceListChange.DetailsChanged),
            rows.Count(r => r.Change == PriceListChange.New), rows.Count(r => r.Change == PriceListChange.Missing),
            rows.Where(r => r.Change is PriceListChange.PriceUp or PriceListChange.PriceDown).Sum(r => r.Products.Count));
        return new PriceListReview(ToItem(import, by), summary, rows);
    }

    public async Task<PriceListImportItem> ApplyAsync(int id, ApplyPriceListRequest request, CancellationToken ct)
    {
        var import = await Find(id, ct);
        if (import.Status != PriceListImportStatus.Ready) throw new BusinessRuleException("Only a price list that has been read and not applied yet can be applied.");
        var (matches, _) = await MatchAsync(import, ct);
        var source = $"{import.Brand} price list {import.Edition ?? import.CreatedAt.ToString("dd MMM yyyy")}";
        var reason = $"{source} ({import.FileName})";

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int updated = 0, added = 0, productsChanged = 0;
        var ratios = new Dictionary<int, (decimal? OldList, decimal? NewList)>();
        foreach (var (row, item) in matches)
        {
            if (item is null)
            {
                if (!request.AddNewFilters) continue;
                db.FilterCatalog.Add(new FilterCatalogItem
                {
                    Brand = import.Brand, Kind = row.Kind, PartNo = row.PartNo, MakerNo = row.MakerNo, CrossReference = row.CrossRef,
                    MakeGroup = row.Make, Applications = row.Applications, ListPrice = row.Price, Source = source
                });
                added++;
                continue;
            }
            ratios[item.Id] = (item.ListPrice, row.Price);
            if (item.ListPrice != row.Price || item.Applications != row.Applications || item.MakerNo != row.MakerNo || item.CrossReference != row.CrossRef)
                updated++;
            item.ListPrice = row.Price;
            item.Applications = row.Applications;
            item.MakerNo = row.MakerNo;
            item.CrossReference = row.CrossRef;
            item.Source = source;
        }

        if (request.ProductPrices != ProductPriceMode.Keep)
        {
            var ids = ratios.Keys.ToList();
            var products = await db.Products.Where(p => p.FilterCatalogItemId != null && ids.Contains(p.FilterCatalogItemId.Value)).ToListAsync(ct);
            foreach (var p in products)
            {
                var (oldList, newList) = ratios[p.FilterCatalogItemId!.Value];
                if (newList is null || oldList == newList) continue;
                decimal? selling = request.ProductPrices switch
                {
                    ProductPriceMode.ListPrice => newList,
                    ProductPriceMode.SameChange when oldList is > 0 => Math.Round(p.SellingPrice * newList.Value / oldList.Value, 0, MidpointRounding.AwayFromZero),
                    _ => null
                };
                if (selling is null || selling == p.SellingPrice || selling <= 0) continue;
                db.PriceHistory.Add(new PriceHistory { ProductId = p.Id, Field = "Selling", OldValue = p.SellingPrice, NewValue = selling, Reason = reason });
                if (request.UpdateMinPrice && p.MinSellingPrice is > 0 && p.SellingPrice > 0)
                {
                    var min = Math.Min(Math.Round(p.MinSellingPrice.Value * selling.Value / p.SellingPrice, 0, MidpointRounding.AwayFromZero), selling.Value);
                    db.PriceHistory.Add(new PriceHistory { ProductId = p.Id, Field = "Minimum", OldValue = p.MinSellingPrice, NewValue = min, Reason = reason });
                    p.MinSellingPrice = min;
                }
                else if (p.MinSellingPrice > selling) p.MinSellingPrice = selling;
                p.SellingPrice = selling.Value;
                productsChanged++;
            }
        }

        import.Status = PriceListImportStatus.Applied;
        import.AppliedAt = DateTime.UtcNow;
        import.AppliedSummary = $"{updated} filter(s) updated, {added} added" +
                                (request.ProductPrices == ProductPriceMode.Keep ? ", our selling prices kept" : $", {productsChanged} of our product price(s) changed");
        await db.SaveChangesAsync(ct);
        // New oil filters also become products under Product creation
        await ProductCatalogSync.SyncOilFiltersAsync(db, ct);
        await tx.CommitAsync(ct);
        return ToItem(import, null);
    }

    public async Task DiscardAsync(int id, CancellationToken ct)
    {
        var import = await Find(id, ct);
        if (import.Status == PriceListImportStatus.Applied) throw new BusinessRuleException("This price list has already been applied.");
        import.Status = PriceListImportStatus.Discarded;
        await db.SaveChangesAsync(ct);
    }

    // Same filter = same kind and part no. under the same make; otherwise the only one with that kind and part no.
    private async Task<(List<(PriceListRow Row, FilterCatalogItem? Item)> Matches, List<FilterCatalogItem> Missing)> MatchAsync(PriceListImport import, CancellationToken ct)
    {
        var rows = JsonSerializer.Deserialize<List<PriceListRow>>(import.RowsJson!, Json) ?? [];
        var catalog = await db.FilterCatalog.Where(f => f.Brand == import.Brand).ToListAsync(ct);
        var byKey = catalog.ToDictionary(f => (f.Kind, f.PartNo.ToUpperInvariant(), f.MakeGroup.ToUpperInvariant()));
        var byPart = catalog.GroupBy(f => (f.Kind, f.PartNo.ToUpperInvariant())).ToDictionary(g => g.Key, g => g.ToList());
        var used = new HashSet<int>();
        var matches = new List<(PriceListRow, FilterCatalogItem?)>();
        foreach (var row in rows.DistinctBy(r => (r.Kind, r.PartNo.ToUpperInvariant(), r.Make.ToUpperInvariant())))
        {
            var part = row.PartNo.ToUpperInvariant();
            byKey.TryGetValue((row.Kind, part, row.Make.ToUpperInvariant()), out var item);
            if (item is null && byPart.TryGetValue((row.Kind, part), out var same) && same.Count(f => !used.Contains(f.Id)) == 1)
                item = same.First(f => !used.Contains(f.Id));
            if (item is not null && !used.Add(item.Id)) item = null;
            matches.Add((row, item));
        }
        return (matches, catalog.Where(f => !used.Contains(f.Id)).ToList());
    }

    private static void Fail(PriceListImport import, string error)
    {
        import.Status = PriceListImportStatus.Failed;
        import.Error = error.Length > 1000 ? error[..1000] : error;
    }

    private async Task<PriceListImport> Find(int id, CancellationToken ct) =>
        await db.PriceListImports.FirstOrDefaultAsync(i => i.Id == id, ct) ?? throw new NotFoundException(nameof(PriceListImport), id);

    private static PriceListImportItem ToItem(PriceListImport i, string? by) =>
        new(i.Id, i.Brand, i.FileName, i.Status, i.Reader, i.Edition, i.Error, i.RowCount, i.CreatedAt, by, i.AppliedAt, i.AppliedSummary);
}

public class PriceListWorker(PriceListQueue queue, IServiceScopeFactory scopes, ILogger<PriceListWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Pick up uploads left mid-way by a restart
        using (var scope = scopes.CreateScope())
        {
            try
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                foreach (var id in await db.PriceListImports.Where(i => i.Status == PriceListImportStatus.Reading).Select(i => i.Id).ToListAsync(stoppingToken))
                    await queue.EnqueueAsync(id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not re-queue price list uploads");
            }
        }

        await foreach (var id in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<PriceListImportService>().ProcessAsync(id, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "Price list worker failed for import {Id}", id);
            }
        }
    }
}
