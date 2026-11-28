namespace ShopManagement.Api.Domain;

// Template that decides which attributes a product has
public class ProductType : BaseEntity
{
    public required string Name { get; set; }
    public string? Description { get; set; }
    public bool TracksExpiry { get; set; }
    public bool HasWarranty { get; set; }
    public bool HasVehicleCompatibility { get; set; }
    public bool IsActive { get; set; } = true;

    public int CategoryId { get; set; }
    public Category Category { get; set; } = null!;
    public ICollection<AttributeDefinition> Attributes { get; set; } = [];
}
