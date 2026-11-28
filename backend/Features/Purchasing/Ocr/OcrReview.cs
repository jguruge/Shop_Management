using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Purchasing.Ocr;

public enum FieldState { Ok, Check, Missing }

public record FieldInfo(FieldState State, double? Confidence, string? Note);

public record ProductSuggestion(int ProductId, string Name, string Sku, string? UnitSymbol, double Score);

public record ReviewLine(
    int? ItemNo, string? SupplierItemCode, string? Description, decimal? PackQty, string? PackUnitCode, string PackUnitName,
    decimal? Litres, decimal? RatePerPack, decimal? Discount, decimal? PrintedLineTotal,
    int? ProductId, string? MatchedBy, decimal? UnitFactor, IReadOnlyList<ProductSuggestion> Suggestions,
    FieldState State, string? Note);

public record CheckResult(string Name, bool Passed, string Message);

public record SupplierMatch(int? SupplierId, string? Name, string? Phone, string? Email, string? VatNo, string? Address, string? MatchedBy, string DateFormat);

// What the review screen loads: OCR values, matches, per-field states and the cross-checks (srs/08 §8.5)
public record OcrReview(
    int DocumentId, OcrStatus Status, string? Error, string? Provider, int? DurationMs, int? PurchaseInvoiceId,
    SupplierMatch? Supplier,
    string? InvoiceNo, DateOnly? InvoiceDate, DateOnly? SupplyDate, DateOnly? DueDate,
    string? OrderNo, string? OurCustomerCode, string? PurchaserName, string? PlaceOfSupply, string? ModeOfDelivery,
    PurchasePaymentType PaymentType,
    decimal? Subtotal, decimal? TotalLitres, decimal? Discount, decimal? Tax, decimal? OtherCharges, decimal? GrandTotal,
    string? AmountInWords,
    IReadOnlyList<ReviewLine> Lines,
    IReadOnlyDictionary<string, FieldInfo> Fields,
    IReadOnlyList<CheckResult> Checks,
    IReadOnlyList<string> Warnings,
    OcrInvoice? Raw);
