using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Purchasing.Services;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Storage;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Purchasing.Ocr;

public record UploadResult(int DocumentId, bool Duplicate, int? PurchaseInvoiceId, OcrStatus Status);

// Documents waiting for OCR; processed one at a time by OcrWorker
public class OcrQueue
{
    private readonly Channel<int> _channel = Channel.CreateUnbounded<int>();
    public ValueTask EnqueueAsync(int documentId) => _channel.Writer.WriteAsync(documentId);
    public IAsyncEnumerable<int> ReadAllAsync(CancellationToken ct) => _channel.Reader.ReadAllAsync(ct);
}

public class InvoiceOcrService(
    AppDbContext db,
    IFileStorage storage,
    OcrQueue queue,
    IInvoiceOcrProvider provider,
    SettingsService settings,
    PurchaseInvoiceService invoices,
    ILogger<InvoiceOcrService> logger)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static readonly Dictionary<string, string> AllowedTypes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".pdf"] = "application/pdf"
    };

    // FR-OCR-01/04/05
    public async Task<UploadResult> UploadAsync(IFormFile file, bool runOcr, CancellationToken ct)
    {
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is ".heic" or ".heif")
            throw new BusinessRuleException("HEIC photos are converted to JPG in the browser; please upload again from the app.");
        if (!AllowedTypes.TryGetValue(ext, out var contentType))
            throw new BusinessRuleException("Upload a JPG, PNG, WebP or PDF file.");
        if (file.Length > 15 * 1024 * 1024) throw new BusinessRuleException("The file must be 15 MB or smaller.");

        using var buffer = new MemoryStream();
        await file.CopyToAsync(buffer, ct);
        var hash = Convert.ToHexString(SHA256.HashData(buffer.ToArray()));

        var existing = await db.InvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.FileHash == hash, ct);
        if (existing is not null)
            return new UploadResult(existing.Id, true, existing.PurchaseInvoiceId, existing.OcrStatus);

        buffer.Position = 0;
        var key = await storage.SaveAsync(buffer, "invoices", ext, ct);
        var doc = new InvoiceDocument
        {
            StorageKey = key, FileName = Path.GetFileName(file.FileName), ContentType = contentType, FileHash = hash,
            SizeBytes = file.Length, OcrStatus = runOcr ? OcrStatus.Pending : OcrStatus.Failed,
            OcrError = runOcr ? null : "Manual entry"
        };
        db.InvoiceDocuments.Add(doc);
        await db.SaveChangesAsync(ct);
        if (runOcr) await queue.EnqueueAsync(doc.Id);
        return new UploadResult(doc.Id, false, null, doc.OcrStatus);
    }

    public async Task RetryAsync(int documentId, CancellationToken ct)
    {
        var doc = await db.InvoiceDocuments.FindAsync([documentId], ct) ?? throw new NotFoundException("Document", documentId);
        doc.OcrStatus = OcrStatus.Pending;
        doc.OcrError = null;
        await db.SaveChangesAsync(ct);
        await queue.EnqueueAsync(documentId);
    }

    // Runs on the background worker (FR-OCR-11)
    public async Task ProcessAsync(int documentId, CancellationToken ct)
    {
        var doc = await db.InvoiceDocuments.FindAsync([documentId], ct);
        if (doc is null || doc.OcrStatus is OcrStatus.Done) return;

        doc.OcrStatus = OcrStatus.Processing;
        doc.OcrProvider = provider.Name;
        await db.SaveChangesAsync(ct);

        var started = DateTime.UtcNow;
        try
        {
            await using var stream = await storage.OpenAsync(doc.StorageKey, ct) ?? throw new InvalidOperationException("The file is missing.");
            using var ms = new MemoryStream();
            await stream.CopyToAsync(ms, ct);
            var result = await provider.ExtractAsync(ms.ToArray(), doc.ContentType, ct);
            doc.OcrResultJson = JsonSerializer.Serialize(result, Json);
            doc.OcrStatus = OcrStatus.Done;
            doc.OcrError = null;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // FR-OCR-33: on failure the screen falls back to manual entry with the image visible
            logger.LogWarning(ex, "OCR failed for document {Id}", documentId);
            doc.OcrStatus = OcrStatus.Failed;
            doc.OcrError = ex is OcrNotConfiguredException or InvalidOperationException ? ex.Message : "Could not read the invoice. Please enter it manually.";
        }
        doc.OcrDurationMs = (int)(DateTime.UtcNow - started).TotalMilliseconds;
        await db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Stream, string ContentType, string FileName)> OpenFileAsync(int documentId, CancellationToken ct)
    {
        var doc = await db.InvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct) ?? throw new NotFoundException("Document", documentId);
        var stream = await storage.OpenAsync(doc.StorageKey, ct) ?? throw new NotFoundException("File", documentId);
        return (stream, doc.ContentType, doc.FileName);
    }

    // Builds the review screen data: matches, interpreted dates, checks and field states (srs/08 §8.3–8.5, 8.9)
    public async Task<OcrReview> ReviewAsync(int documentId, CancellationToken ct)
    {
        var doc = await db.InvoiceDocuments.AsNoTracking().FirstOrDefaultAsync(d => d.Id == documentId, ct) ?? throw new NotFoundException("Document", documentId);
        var raw = doc.OcrResultJson is null ? null : JsonSerializer.Deserialize<OcrInvoice>(doc.OcrResultJson, Json);
        if (raw is null)
            return new OcrReview(doc.Id, doc.OcrStatus, doc.OcrError, doc.OcrProvider, doc.OcrDurationMs, doc.PurchaseInvoiceId, null,
                null, null, null, null, null, null, null, null, null, PurchasePaymentType.Credit, null, null, null, null, null, null, null,
                [], new Dictionary<string, FieldInfo>(), [], [], null);

        var app = await settings.GetAsync(ct);
        var warnings = new List<string>();
        var checks = new List<CheckResult>();
        var fields = new Dictionary<string, FieldInfo>();
        double? Conf(string key) => raw.Confidence.TryGetValue(key, out var c) ? c : null;

        // Supplier (FR-OCR-12)
        var supplier = await MatchSupplierAsync(raw.Supplier, ct);
        fields["supplier"] = supplier.SupplierId is null
            ? new FieldInfo(raw.Supplier?.Name is null ? FieldState.Missing : FieldState.Check, Conf("supplier"), "New supplier — check details and save")
            : new FieldInfo(Conf("supplier") < 0.8 ? FieldState.Check : FieldState.Ok, Conf("supplier"), $"Matched by {supplier.MatchedBy}");

        // Dates (FR-OCR-40): written-out dates are unambiguous and anchor the numeric ones
        var today = ShopClock.Today;
        var format = supplier.DateFormat;
        var anchors = new List<DateOnly>();
        foreach (var t in new[] { raw.DueDateText, raw.InvoiceDateText, raw.SupplyDateText })
            if (t is not null && t.Any(char.IsLetter) && InvoiceParsing.ParseDate(t, format, [], today).Value is { } a) anchors.Add(a);

        var invoiceDate = InvoiceParsing.ParseDate(raw.InvoiceDateText, format, anchors, today);
        var dateAnchors = invoiceDate.Value is { } inv ? anchors.Append(inv).ToList() : anchors;
        var supplyDate = InvoiceParsing.ParseDate(raw.SupplyDateText, format, dateAnchors, today);
        var dueDate = InvoiceParsing.ParseDate(raw.DueDateText, format, dateAnchors, today);
        foreach (var d in new[] { invoiceDate, supplyDate, dueDate }.Where(d => d.Note is not null)) warnings.Add(d.Note!);
        fields["invoiceDate"] = invoiceDate.Value is null ? new FieldInfo(FieldState.Missing, Conf("invoiceDate"), invoiceDate.Note)
            : new FieldInfo(invoiceDate.Ambiguous || Conf("invoiceDate") < 0.8 ? FieldState.Check : FieldState.Ok, Conf("invoiceDate"), invoiceDate.Note);
        if (dueDate.Value is not null && invoiceDate.Value is not null && dueDate.Value < invoiceDate.Value)
            warnings.Add("The due date is before the invoice date. Check both dates.");

        fields["invoiceNo"] = string.IsNullOrWhiteSpace(raw.InvoiceNo) ? new FieldInfo(FieldState.Missing, Conf("invoiceNo"), null)
            : new FieldInfo(Conf("invoiceNo") < 0.8 ? FieldState.Check : FieldState.Ok, Conf("invoiceNo"), null);
        if (supplier.SupplierId is not null && !string.IsNullOrWhiteSpace(raw.InvoiceNo) &&
            await db.PurchaseInvoices.AnyAsync(i => i.SupplierId == supplier.SupplierId && i.SupplierInvoiceNo == raw.InvoiceNo.Trim(), ct))
        {
            warnings.Add($"Invoice {raw.InvoiceNo} from this supplier is already in the system.");
            fields["invoiceNo"] = new FieldInfo(FieldState.Check, Conf("invoiceNo"), "Already entered");
        }

        // Lines and matching (FR-OCR-22)
        var lines = new List<ReviewLine>();
        foreach (var l in raw.Lines)
            lines.Add(await BuildLineAsync(supplier.SupplierId, l, ct));

        // Cross-checks with ± LKR 1 tolerance (FR-OCR-14/16)
        var tol = PurchaseInvoiceService.Tolerance;
        for (var i = 0; i < raw.Lines.Count; i++)
        {
            var l = raw.Lines[i];
            if (l.PackQty is null || l.RatePerPack is null || l.LineTotal is null) continue;
            var calc = l.PackQty.Value * l.RatePerPack.Value - (l.Discount ?? 0);
            var diff = Math.Abs(calc - l.LineTotal.Value);
            checks.Add(new CheckResult($"Line {i + 1} amount", diff <= tol,
                diff <= tol ? (diff == 0 ? "Qty × rate matches" : $"Qty × rate matches (difference {diff:N2})")
                            : $"Qty × rate = {calc:N2} but printed {l.LineTotal:N2}"));
        }
        var linesSum = raw.Lines.Sum(l => l.LineTotal ?? 0);
        if (raw.Subtotal is not null)
            checks.Add(new CheckResult("Subtotal", Math.Abs(linesSum - raw.Subtotal.Value) <= tol,
                $"Lines add up to {linesSum:N2}; subtotal {raw.Subtotal:N2}"));
        var expectedTotal = (raw.Subtotal ?? linesSum) - (raw.Discount ?? 0) + (raw.Tax ?? 0) + (raw.OtherCharges ?? 0);
        if (raw.GrandTotal is not null)
            checks.Add(new CheckResult("Grand total", Math.Abs(expectedTotal - raw.GrandTotal.Value) <= tol,
                $"Subtotal − discount + tax + charges = {expectedTotal:N2}; printed {raw.GrandTotal:N2}"));
        var words = InvoiceParsing.WordsToAmount(raw.AmountInWords);
        if (words is not null && raw.GrandTotal is not null)
            checks.Add(new CheckResult("Amount in words", Math.Abs(words.Value - raw.GrandTotal.Value) <= tol,
                $"'{raw.AmountInWords}' = {words:N2}"));
        if (raw.TotalLitres is not null && raw.Lines.Any(l => l.Litres != null))
        {
            var litres = raw.Lines.Sum(l => l.Litres ?? 0);
            checks.Add(new CheckResult("Total litres", Math.Abs(litres - raw.TotalLitres.Value) <= 0.01m, $"Lines {litres:0.##} L; printed {raw.TotalLitres:0.##} L"));
        }
        var totalOk = checks.Where(c => c.Name is "Grand total" or "Amount in words").All(c => c.Passed);
        fields["grandTotal"] = raw.GrandTotal is null ? new FieldInfo(FieldState.Missing, Conf("grandTotal"), null)
            : new FieldInfo(!totalOk || Conf("grandTotal") < 0.8 ? FieldState.Check : FieldState.Ok, Conf("grandTotal"), null);

        // Is this invoice for our shop? (FR-OCR-43)
        if (!string.IsNullOrWhiteSpace(raw.PurchaserName) || !string.IsNullOrWhiteSpace(raw.OurCustomerCode))
        {
            var ourCode = supplier.SupplierId is null ? null
                : await db.Suppliers.Where(s => s.Id == supplier.SupplierId).Select(s => s.OurCustomerCode).FirstOrDefaultAsync(ct);
            var codeMatches = ourCode is not null && InvoiceParsing.Squash(ourCode) == InvoiceParsing.Squash(raw.OurCustomerCode);
            var nameMatches = raw.PurchaserName is not null && InvoiceParsing.Similarity(app.Shop.Name, raw.PurchaserName) > 0 &&
                              InvoiceParsing.Tokens(app.Shop.Name).All(t => InvoiceParsing.Tokens(raw.PurchaserName).Contains(t));
            var passed = codeMatches || nameMatches;
            checks.Add(new CheckResult("Invoice is for this shop", passed,
                passed ? $"Purchaser '{raw.PurchaserName}'" + (codeMatches ? $", customer code {raw.OurCustomerCode}" : "")
                       : $"Purchaser '{raw.PurchaserName}' / code '{raw.OurCustomerCode}' does not match {app.Shop.Name}. This invoice may not be for this shop."));
        }

        foreach (var c in checks.Where(c => !c.Passed)) warnings.Add(c.Message);

        // FR-OCR-19: no ticked box means credit
        var ticked = raw.PaymentBoxesTicked.Select(b => b.ToLowerInvariant()).ToList();
        var paymentType = ticked.Count == 0 ? PurchasePaymentType.Credit : PurchasePaymentType.Cash;

        var resolvedDue = dueDate.Value ?? (invoiceDate.Value is { } idt && supplier.SupplierId is not null
            ? idt.AddDays(await db.Suppliers.Where(s => s.Id == supplier.SupplierId).Select(s => s.PaymentTermsDays).FirstAsync(ct))
            : null);

        return new OcrReview(doc.Id, doc.OcrStatus, doc.OcrError, doc.OcrProvider, doc.OcrDurationMs, doc.PurchaseInvoiceId, supplier,
            raw.InvoiceNo?.Trim(), invoiceDate.Value, supplyDate.Value ?? invoiceDate.Value, resolvedDue,
            raw.OrderNo, raw.OurCustomerCode, raw.PurchaserName, raw.PlaceOfSupply, raw.ModeOfDelivery, paymentType,
            raw.Subtotal, raw.TotalLitres, raw.Discount, raw.Tax, raw.OtherCharges, raw.GrandTotal, raw.AmountInWords,
            lines, fields, checks, warnings.Distinct().ToList(), raw);
    }

    private async Task<SupplierMatch> MatchSupplierAsync(OcrSupplier? s, CancellationToken ct)
    {
        if (s is null) return new SupplierMatch(null, null, null, null, null, null, null, "dd/MM/yyyy");
        var suppliers = await db.Suppliers.AsNoTracking().Where(x => x.IsActive).ToListAsync(ct);

        string? by = null;
        Supplier? match = null;
        var phone = InvoiceParsing.Digits(s.Phone);
        if (phone.Length >= 9)
        {
            var last9 = phone[^9..];
            match = suppliers.FirstOrDefault(x => new[] { x.Phone, x.Phone2 }.Any(p => InvoiceParsing.Digits(p).EndsWith(last9)));
            by = match is null ? null : "phone";
        }
        if (match is null && !string.IsNullOrWhiteSpace(s.Email))
        {
            match = suppliers.FirstOrDefault(x => string.Equals(x.Email, s.Email.Trim(), StringComparison.OrdinalIgnoreCase));
            by = match is null ? null : "email";
        }
        if (match is null && !string.IsNullOrWhiteSpace(s.VatNo))
        {
            match = suppliers.FirstOrDefault(x => x.VatNo != null && InvoiceParsing.Squash(x.VatNo) == InvoiceParsing.Squash(s.VatNo));
            by = match is null ? null : "VAT number";
        }
        if (match is null && !string.IsNullOrWhiteSpace(s.Name))
        {
            var name = InvoiceParsing.Squash(s.Name);
            match = suppliers.FirstOrDefault(x => InvoiceParsing.Squash(x.Name) == name)
                    ?? suppliers.OrderByDescending(x => InvoiceParsing.Similarity(x.Name, s.Name)).FirstOrDefault(x => InvoiceParsing.Similarity(x.Name, s.Name) >= 0.6);
            by = match is null ? null : "name";
        }

        return match is null
            ? new SupplierMatch(null, s.Name, s.Phone, s.Email, s.VatNo, s.Address, null, "dd/MM/yyyy")
            : new SupplierMatch(match.Id, match.Name, match.Phone, match.Email, match.VatNo, match.Address, by, match.InvoiceDateFormat);
    }

    private async Task<ReviewLine> BuildLineAsync(int? supplierId, OcrLine l, CancellationToken ct)
    {
        var litres = l.Litres ?? (l.PackQty is > 0 && InvoiceParsing.LitresInDescription(l.Description) is { } perPack ? perPack * l.PackQty : null);
        int? productId = null;
        string? matchedBy = null;
        decimal? factor = null;

        // 1. Remembered supplier item mapping
        if (supplierId is not null)
        {
            var mapping = await invoices.FindMappingAsync(supplierId.Value, l.SupplierItemCode, l.Description, ct);
            if (mapping is not null) { productId = mapping.ProductId; matchedBy = "Supplier mapping"; factor = mapping.UnitFactor; }
        }

        // 2. Barcode / OEM part number / SKU equal to the printed item code
        if (productId is null && !string.IsNullOrWhiteSpace(l.SupplierItemCode))
        {
            var code = l.SupplierItemCode.Trim().ToUpperInvariant();
            productId = await db.Products.AsNoTracking()
                .Where(p => p.Barcode == l.SupplierItemCode.Trim() || p.Sku == code || p.PartNumbers.Any(n => n.PartNumber == code))
                .Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
            if (productId is not null) matchedBy = "Part number / SKU";
        }

        // 3. Name similarity suggestions
        var suggestions = new List<ProductSuggestion>();
        if (!string.IsNullOrWhiteSpace(l.Description))
        {
            var tokens = InvoiceParsing.Tokens(l.Description).Where(t => t.Length >= 3).Take(6).ToList();
            var candidates = tokens.Count == 0 ? [] : await db.Products.AsNoTracking()
                .Where(p => p.Status != ProductStatus.Inactive && tokens.Any(t => EF.Functions.ILike(p.Name, "%" + t + "%")))
                .Select(p => new { p.Id, p.Name, p.Sku, Unit = p.Unit != null ? p.Unit.Symbol : null })
                .Take(200).ToListAsync(ct);
            suggestions = candidates
                .Select(c => new ProductSuggestion(c.Id, c.Name, c.Sku, c.Unit, Math.Round(InvoiceParsing.Similarity(c.Name, l.Description), 2)))
                .Where(s => s.Score >= 0.25).OrderByDescending(s => s.Score).Take(5).ToList();

            if (productId is null && suggestions.Count > 0 && suggestions[0].Score >= 0.75 &&
                (suggestions.Count == 1 || suggestions[0].Score - suggestions[1].Score >= 0.15))
            {
                productId = suggestions[0].ProductId;
                matchedBy = "Name match";
            }
        }

        // Sell units per pack for litre products (FR-OCR-41)
        if (productId is not null && factor is null && litres is > 0 && l.PackQty is > 0)
        {
            var unit = await db.Products.Where(p => p.Id == productId).Select(p => p.Unit != null ? p.Unit.Symbol : null).FirstOrDefaultAsync(ct);
            if (unit == "L") factor = Math.Round(litres.Value / l.PackQty.Value, 3);
        }

        var missing = l.PackQty is null || l.RatePerPack is null;
        var state = missing || productId is null ? (missing ? FieldState.Missing : FieldState.Check)
                    : matchedBy == "Name match" || l.Confidence < 0.8 ? FieldState.Check : FieldState.Ok;
        var note = productId is null ? "Pick a product or create a new one" : matchedBy == "Name match" ? "Matched by name — please confirm" : null;

        return new ReviewLine(l.ItemNo, l.SupplierItemCode, l.Description, l.PackQty, l.PackUnit?.ToUpperInvariant(),
            InvoiceParsing.PackUnitName(l.PackUnit), litres, l.RatePerPack, l.Discount, l.LineTotal,
            productId, matchedBy, factor, suggestions, state, note);
    }
}

public class OcrWorker(OcrQueue queue, IServiceScopeFactory scopes, ILogger<OcrWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Pick up documents left pending by a restart
        using (var scope = scopes.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            try
            {
                var pending = await db.InvoiceDocuments.Where(d => d.OcrStatus == OcrStatus.Pending || d.OcrStatus == OcrStatus.Processing)
                    .Select(d => d.Id).ToListAsync(stoppingToken);
                foreach (var id in pending) await queue.EnqueueAsync(id);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogWarning(ex, "Could not re-queue pending OCR documents");
            }
        }

        await foreach (var id in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<InvoiceOcrService>().ProcessAsync(id, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "OCR worker failed for document {Id}", id);
            }
        }
    }
}
