namespace ShopManagement.Api.Domain;

public enum PurchaseRequestStatus { Draft, Sent, Cancelled }

// What the shop wants a supplier to supply: items and quantities, shared with the supplier as a branded PDF (no prices)
public class PurchaseRequest : BaseEntity
{
    public required string RequestNo { get; set; }
    public DateOnly RequestDate { get; set; }
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public DateOnly? NeededBy { get; set; }
    public PurchaseRequestStatus Status { get; set; } = PurchaseRequestStatus.Draft;
    public DateTime? SentAt { get; set; }
    public string? Notes { get; set; }

    public ICollection<PurchaseRequestLine> Lines { get; set; } = [];
}

// One item: a registered product or a name from Product creation (not stocked yet); name/code/unit are kept as printed
public class PurchaseRequestLine
{
    public int Id { get; set; }
    public int PurchaseRequestId { get; set; }
    public PurchaseRequest PurchaseRequest { get; set; } = null!;
    public int LineNo { get; set; }
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    public int? ProductCatalogItemId { get; set; }
    public ProductCatalogItem? ProductCatalogItem { get; set; }
    public required string ItemName { get; set; }
    public string? ItemCode { get; set; }
    public decimal Quantity { get; set; }
    public string? Unit { get; set; }
    public string? Description { get; set; }
}
