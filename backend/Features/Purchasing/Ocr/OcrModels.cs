using System.Text.Json.Serialization;

namespace ShopManagement.Api.Features.Purchasing.Ocr;

// What the OCR provider reads off the invoice, before any matching or validation (srs/08 §8.4)
public record OcrInvoice
{
    public OcrSupplier? Supplier { get; init; }
    public string? InvoiceNo { get; init; }
    // Dates exactly as printed; interpreted later with the supplier's date format (FR-OCR-40)
    public string? InvoiceDateText { get; init; }
    public string? SupplyDateText { get; init; }
    public string? DueDateText { get; init; }
    public string? OrderNo { get; init; }
    public string? OurCustomerCode { get; init; }
    public string? PurchaserName { get; init; }
    public string? PlaceOfSupply { get; init; }
    public string? ModeOfDelivery { get; init; }
    public List<string> PaymentBoxesTicked { get; init; } = [];
    public List<OcrLine> Lines { get; init; } = [];
    public decimal? Subtotal { get; init; }
    public decimal? TotalLitres { get; init; }
    public decimal? Discount { get; init; }
    public decimal? Tax { get; init; }
    public decimal? OtherCharges { get; init; }
    public decimal? GrandTotal { get; init; }
    public string? AmountInWords { get; init; }
    public Dictionary<string, double> Confidence { get; init; } = [];
}

public record OcrSupplier(string? Name, string? Phone, string? Email, string? VatNo, string? Address);

public record OcrLine
{
    public int? ItemNo { get; init; }
    public string? SupplierItemCode { get; init; }
    public string? Description { get; init; }
    public decimal? PackQty { get; init; }
    public string? PackUnit { get; init; }
    public decimal? Litres { get; init; }
    public decimal? RatePerPack { get; init; }
    public decimal? Discount { get; init; }
    public decimal? LineTotal { get; init; }
    public double? Confidence { get; init; }
}

public class OcrNotConfiguredException(string message) : Exception(message);

public interface IInvoiceOcrProvider
{
    string Name { get; }
    Task<OcrInvoice> ExtractAsync(byte[] content, string contentType, CancellationToken ct);
}

public static class OcrSchema
{
    // JSON schema for structured output: every property present, null when not printed
    public const string Json = """
    {
      "type": "object",
      "additionalProperties": false,
      "required": ["supplier","invoiceNo","invoiceDateText","supplyDateText","dueDateText","orderNo","ourCustomerCode",
                   "purchaserName","placeOfSupply","modeOfDelivery","paymentBoxesTicked","lines","subtotal","totalLitres",
                   "discount","tax","otherCharges","grandTotal","amountInWords","confidence"],
      "properties": {
        "supplier": {
          "type": "object", "additionalProperties": false,
          "required": ["name","phone","email","vatNo","address"],
          "properties": {
            "name": {"type": ["string","null"]}, "phone": {"type": ["string","null"]},
            "email": {"type": ["string","null"]}, "vatNo": {"type": ["string","null"]}, "address": {"type": ["string","null"]}
          }
        },
        "invoiceNo": {"type": ["string","null"]},
        "invoiceDateText": {"type": ["string","null"]},
        "supplyDateText": {"type": ["string","null"]},
        "dueDateText": {"type": ["string","null"]},
        "orderNo": {"type": ["string","null"]},
        "ourCustomerCode": {"type": ["string","null"]},
        "purchaserName": {"type": ["string","null"]},
        "placeOfSupply": {"type": ["string","null"]},
        "modeOfDelivery": {"type": ["string","null"]},
        "paymentBoxesTicked": {"type": "array", "items": {"type": "string"}},
        "lines": {
          "type": "array",
          "items": {
            "type": "object", "additionalProperties": false,
            "required": ["itemNo","supplierItemCode","description","packQty","packUnit","litres","ratePerPack","discount","lineTotal","confidence"],
            "properties": {
              "itemNo": {"type": ["integer","null"]},
              "supplierItemCode": {"type": ["string","null"]},
              "description": {"type": ["string","null"]},
              "packQty": {"type": ["number","null"]},
              "packUnit": {"type": ["string","null"]},
              "litres": {"type": ["number","null"]},
              "ratePerPack": {"type": ["number","null"]},
              "discount": {"type": ["number","null"]},
              "lineTotal": {"type": ["number","null"]},
              "confidence": {"type": ["number","null"]}
            }
          }
        },
        "subtotal": {"type": ["number","null"]},
        "totalLitres": {"type": ["number","null"]},
        "discount": {"type": ["number","null"]},
        "tax": {"type": ["number","null"]},
        "otherCharges": {"type": ["number","null"]},
        "grandTotal": {"type": ["number","null"]},
        "amountInWords": {"type": ["string","null"]},
        "confidence": {
          "type": "object", "additionalProperties": false,
          "required": ["supplier","invoiceNo","invoiceDate","grandTotal","lines"],
          "properties": {
            "supplier": {"type": "number"}, "invoiceNo": {"type": "number"}, "invoiceDate": {"type": "number"},
            "grandTotal": {"type": "number"}, "lines": {"type": "number"}
          }
        }
      }
    }
    """;
}
