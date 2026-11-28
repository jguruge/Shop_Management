namespace ShopManagement.Api.Domain;

public class PurchaseInvoice : BaseEntity
{
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public required string SupplierInvoiceNo { get; set; }
    public DateOnly InvoiceDate { get; set; }
    public DateOnly? SupplyDate { get; set; }
    public DateOnly? DueDate { get; set; }
    public string? SupplierOrderNo { get; set; }
    public string? PlaceOfSupply { get; set; }
    public string? DeliveryMode { get; set; }
    public PurchasePaymentType PaymentType { get; set; } = PurchasePaymentType.Credit;

    public decimal Subtotal { get; set; }
    public decimal? TotalLitres { get; set; }
    public decimal Discount { get; set; }
    public decimal Tax { get; set; }
    public decimal OtherCharges { get; set; }
    public decimal GrandTotal { get; set; }
    public decimal? PrintedGrandTotal { get; set; }
    public decimal PaidAmount { get; set; }

    public PurchaseInvoiceStatus Status { get; set; } = PurchaseInvoiceStatus.Draft;
    public InvoiceSource Source { get; set; } = InvoiceSource.Manual;
    public DateTime? PostedAt { get; set; }
    public string? Notes { get; set; }

    public ICollection<PurchaseInvoiceLine> Lines { get; set; } = [];
    public ICollection<InvoiceDocument> Documents { get; set; } = [];
}

public class PurchaseInvoiceLine
{
    public int Id { get; set; }
    public int PurchaseInvoiceId { get; set; }
    public PurchaseInvoice PurchaseInvoice { get; set; } = null!;
    public int LineNo { get; set; }

    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public string? SupplierItemCode { get; set; }
    public string? SupplierDescription { get; set; }

    public decimal PackQty { get; set; }
    public string? PackUnitCode { get; set; }
    public decimal? Litres { get; set; }
    // Sell units per pack (e.g. 210 L per drum); StockQty = PackQty × UnitFactor
    public decimal UnitFactor { get; set; } = 1;
    public decimal StockQty { get; set; }

    public decimal RatePerPack { get; set; }
    public decimal Discount { get; set; }
    public decimal LineTotal { get; set; }
}

public class InvoiceDocument : BaseEntity
{
    public int? PurchaseInvoiceId { get; set; }
    public PurchaseInvoice? PurchaseInvoice { get; set; }
    public required string StorageKey { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public required string FileHash { get; set; }
    public long SizeBytes { get; set; }

    public OcrStatus OcrStatus { get; set; } = OcrStatus.Pending;
    public string? OcrProvider { get; set; }
    public string? OcrResultJson { get; set; }
    public string? OcrError { get; set; }
    public int? OcrDurationMs { get; set; }
}
