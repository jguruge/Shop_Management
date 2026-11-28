namespace ShopManagement.Api.Domain;

public class Supplier : BaseEntity
{
    public required string Name { get; set; }
    public string? ContactPerson { get; set; }
    public string? Phone { get; set; }
    public string? Phone2 { get; set; }
    public string? Email { get; set; }
    public string? Address { get; set; }
    public string? VatNo { get; set; }
    public int PaymentTermsDays { get; set; } = 30;
    public string? BankDetails { get; set; }
    public string? OurCustomerCode { get; set; }
    public string InvoiceDateFormat { get; set; } = "dd/MM/yyyy";
    public string? ChequePayeeName { get; set; }
    public string? Notes { get; set; }
    public bool IsActive { get; set; } = true;
}

public class SupplierItemMapping : BaseEntity
{
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public string? SupplierItemCode { get; set; }
    public required string DescriptionKey { get; set; }
    public string? PackUnitCode { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    // Sell units per pack, e.g. 210 (litres per drum)
    public decimal UnitFactor { get; set; } = 1;
}

public class SupplierPayment : BaseEntity
{
    public int SupplierId { get; set; }
    public Supplier Supplier { get; set; } = null!;
    public DateOnly PaymentDate { get; set; }
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; }
    public string? ChequeNo { get; set; }
    public DateOnly? ChequeDate { get; set; }
    public string? Reference { get; set; }
    public string? Note { get; set; }
}
