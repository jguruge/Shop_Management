namespace ShopManagement.Api.Domain;

public class Brand : BaseEntity
{
    public required string Name { get; set; }
    public BrandKind Kind { get; set; } = BrandKind.Aftermarket;
    public string? Country { get; set; }
    public bool IsActive { get; set; } = true;
}
