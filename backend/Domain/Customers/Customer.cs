namespace ShopManagement.Api.Domain;

public class Customer : BaseEntity
{
    public required string Code { get; set; }
    public required string Name { get; set; }
    public CustomerType Type { get; set; } = CustomerType.Regular;
    public required string Mobile { get; set; }
    public string? Phone2 { get; set; }
    public string? NicOrBrn { get; set; }
    public string? Address { get; set; }
    public string? City { get; set; }
    public string? Email { get; set; }

    public bool CreditAllowed { get; set; }
    public decimal CreditLimit { get; set; }
    public int CreditPeriodDays { get; set; } = 30;
    public PriceLevel PriceLevel { get; set; } = PriceLevel.Retail;

    public string? GuarantorName { get; set; }
    public string? GuarantorPhone { get; set; }
    public string? Notes { get; set; }
    public CustomerStatus Status { get; set; } = CustomerStatus.Active;

    public ICollection<CustomerVehicle> Vehicles { get; set; } = [];
    public ICollection<Sale> Sales { get; set; } = [];
}

public class CustomerVehicle
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public required string VehicleNo { get; set; }
    public string? Make { get; set; }
    public string? Model { get; set; }
    public int? Year { get; set; }
}
