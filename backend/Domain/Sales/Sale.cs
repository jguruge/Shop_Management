namespace ShopManagement.Api.Domain;

public class Sale : BaseEntity
{
    public required string SaleNo { get; set; }
    public DateTime SaleDate { get; set; } = DateTime.UtcNow;
    public int? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public int SellerId { get; set; }
    public User Seller { get; set; } = null!;
    public string? VehicleNo { get; set; }

    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal BalanceAmount { get; set; }
    public decimal ReturnedAmount { get; set; }

    public SaleStatus Status { get; set; } = SaleStatus.Completed;
    public string? Notes { get; set; }
    // Goods given without charge (warranty replacement, sample…); approved by a Manager/Admin
    public bool IsFreeOfCharge { get; set; }
    public int? ApprovedById { get; set; }
    public string? VoidReason { get; set; }

    public ICollection<SaleItem> Items { get; set; } = [];
    public ICollection<SalePayment> Payments { get; set; } = [];
    public CreditSale? Credit { get; set; }
}

public class SaleItem
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public int? ProductId { get; set; }
    public Product? Product { get; set; }
    // Snapshot for a manually entered item that is not tracked in inventory.
    public string? ManualName { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal UnitCost { get; set; }
    public decimal Discount { get; set; }
    public decimal LineTotal { get; set; }
    public decimal ReturnedQuantity { get; set; }
    public int? BelowMinApprovedById { get; set; }
    // Quantity is in this unit; stock moves Quantity × UnitFactor of the product's main unit
    public int? SellUnitId { get; set; }
    public string? UnitLabel { get; set; }
    public decimal UnitFactor { get; set; } = 1;
}

public class SalePayment
{
    public int Id { get; set; }
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public PaymentMethod Method { get; set; }
    public decimal Amount { get; set; }
    public string? Reference { get; set; }
    public string? ChequeNo { get; set; }
    public DateOnly? ChequeDate { get; set; }
}

public class SalesReturn : BaseEntity
{
    public required string ReturnNo { get; set; }
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public DateTime ReturnDate { get; set; } = DateTime.UtcNow;
    public string? Reason { get; set; }
    public decimal Amount { get; set; }
    // Part of Amount taken off the customer's credit balance; the rest is refunded in cash
    public decimal CreditedToAccount { get; set; }
    public decimal CashRefund { get; set; }
    public ICollection<SalesReturnItem> Items { get; set; } = [];
}

public class SalesReturnItem
{
    public int Id { get; set; }
    public int SalesReturnId { get; set; }
    public SalesReturn SalesReturn { get; set; } = null!;
    public int SaleItemId { get; set; }
    public int? ProductId { get; set; }
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    public bool Restock { get; set; } = true;
}
