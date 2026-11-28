using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Purchasing.DTOs;

public record SupplierDto(int Id, string Name, string? ContactPerson, string? Phone, string? Phone2, string? Email,
    string? Address, string? VatNo, int PaymentTermsDays, string? BankDetails, string? OurCustomerCode,
    string InvoiceDateFormat, string? ChequePayeeName, string? Notes, bool IsActive,
    decimal TotalPurchased, decimal Balance, DateOnly? LastPurchaseDate);

public record SaveSupplierRequest(
    [Required, StringLength(150)] string Name, string? ContactPerson, string? Phone, string? Phone2, string? Email,
    string? Address, string? VatNo, int PaymentTermsDays, string? BankDetails, string? OurCustomerCode,
    string? InvoiceDateFormat, string? ChequePayeeName, string? Notes, bool IsActive = true);

public record SupplierPaymentRequest([Range(0.01, double.MaxValue)] decimal Amount, PaymentMethod Method, DateOnly? PaymentDate,
    string? ChequeNo, DateOnly? ChequeDate, string? Reference, string? Note);

public record SupplierPaymentDto(int Id, DateOnly PaymentDate, decimal Amount, PaymentMethod Method, string? ChequeNo,
    DateOnly? ChequeDate, string? Reference, string? Note);

public class PurchaseInvoiceQuery : PageQuery
{
    public int? SupplierId { get; set; }
    public PurchaseInvoiceStatus? Status { get; set; }
    public bool? Unpaid { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}

public record PurchaseInvoiceListItem(int Id, string SupplierName, int SupplierId, string SupplierInvoiceNo, DateOnly InvoiceDate,
    DateOnly? DueDate, decimal GrandTotal, decimal PaidAmount, decimal Balance, PurchaseInvoiceStatus Status,
    InvoiceSource Source, PurchasePaymentType PaymentType, int LineCount);

public record PurchaseLineInput
{
    public int? ProductId { get; init; }
    public string? SupplierItemCode { get; init; }
    public string? SupplierDescription { get; init; }
    public decimal PackQty { get; init; }
    public string? PackUnitCode { get; init; }
    public decimal? Litres { get; init; }
    // Sell units per pack; when empty it is worked out from litres, mapping or the product's purchase unit
    public decimal? UnitFactor { get; init; }
    public decimal RatePerPack { get; init; }
    public decimal Discount { get; init; }
    // As printed; checked against PackQty × Rate − Discount
    public decimal? PrintedLineTotal { get; init; }
}

public record SavePurchaseInvoiceRequest
{
    [Range(1, int.MaxValue)] public int SupplierId { get; init; }
    [Required, StringLength(50)] public string SupplierInvoiceNo { get; init; } = "";
    public DateOnly InvoiceDate { get; init; }
    public DateOnly? SupplyDate { get; init; }
    public DateOnly? DueDate { get; init; }
    public string? SupplierOrderNo { get; init; }
    public string? PlaceOfSupply { get; init; }
    public string? DeliveryMode { get; init; }
    public PurchasePaymentType PaymentType { get; init; } = PurchasePaymentType.Credit;
    public decimal Discount { get; init; }
    public decimal Tax { get; init; }
    public decimal OtherCharges { get; init; }
    public decimal? PrintedGrandTotal { get; init; }
    public string? Notes { get; init; }
    public InvoiceSource Source { get; init; } = InvoiceSource.Manual;
    public List<int> DocumentIds { get; init; } = [];
    public List<PurchaseLineInput> Lines { get; init; } = [];
}

public record PurchaseLineDto(int Id, int LineNo, int? ProductId, string? ProductName, string? ProductSku, string? UnitSymbol,
    string? SupplierItemCode, string? SupplierDescription, decimal PackQty, string? PackUnitCode, decimal? Litres,
    decimal UnitFactor, decimal StockQty, decimal RatePerPack, decimal Discount, decimal LineTotal, decimal UnitCost);

public record DocumentDto(int Id, string FileName, string ContentType, OcrStatus OcrStatus, string? OcrError, DateTime CreatedAt);

public record PurchaseInvoiceDetail(int Id, int SupplierId, string SupplierName, string SupplierInvoiceNo, DateOnly InvoiceDate,
    DateOnly? SupplyDate, DateOnly? DueDate, string? SupplierOrderNo, string? PlaceOfSupply, string? DeliveryMode,
    PurchasePaymentType PaymentType, decimal Subtotal, decimal? TotalLitres, decimal Discount, decimal Tax, decimal OtherCharges,
    decimal GrandTotal, decimal? PrintedGrandTotal, decimal PaidAmount, decimal Balance, PurchaseInvoiceStatus Status,
    InvoiceSource Source, DateTime? PostedAt, string? Notes, IReadOnlyList<PurchaseLineDto> Lines,
    IReadOnlyList<DocumentDto> Documents, IReadOnlyList<string> Warnings);

public record PriceReviewItem(int ProductId, string Name, decimal NewCost, decimal SellingPrice, decimal? MinSellingPrice, string Issue);

public record PostResult(PurchaseInvoiceDetail Invoice, IReadOnlyList<PriceReviewItem> PriceReview);

// Purchase requests: what we ask a supplier to supply, shared as a PDF
public class PurchaseRequestQuery : PageQuery
{
    public PurchaseRequestStatus? Status { get; set; }
    public int? SupplierId { get; set; }
}

public record PurchaseRequestListItem(int Id, string RequestNo, DateOnly RequestDate, int SupplierId, string SupplierName,
    DateOnly? NeededBy, PurchaseRequestStatus Status, int LineCount, decimal TotalQuantity, string? CreatedBy);

public record PurchaseRequestLineDto(int Id, int LineNo, int? ProductId, int? ProductCatalogItemId, string ItemName, string? ItemCode,
    decimal Quantity, string? Unit, string? Description, decimal? Stock);

public record PurchaseRequestDetail(int Id, string RequestNo, DateOnly RequestDate, int SupplierId, string SupplierName,
    string? SupplierPhone, string? SupplierEmail, DateOnly? NeededBy, PurchaseRequestStatus Status, DateTime? SentAt, string? Notes,
    string? CreatedBy, DateTime CreatedAt, IReadOnlyList<PurchaseRequestLineDto> Lines);

public record SavePurchaseRequestLine(
    int? ProductId,
    int? ProductCatalogItemId,
    [StringLength(200)] string? ItemName,
    [Range(0.001, 1_000_000)] decimal Quantity,
    [StringLength(30)] string? Unit,
    [StringLength(500)] string? Description);

public record SavePurchaseRequest(
    [Range(1, int.MaxValue)] int SupplierId,
    DateOnly? RequestDate,
    DateOnly? NeededBy,
    [StringLength(1000)] string? Notes,
    List<SavePurchaseRequestLine> Lines);
