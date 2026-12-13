using ShopManagement.Domain.Common;

namespace ShopManagement.Domain.Entities;

public class Product : BaseEntity
{
    public required string Name { get; set; }
    public string? Sku { get; set; }
    public string? Description { get; set; }
    // Price remains the list/selling price for existing clients.
    public decimal Price { get; set; }
    public decimal CostPrice { get; set; }
    public decimal MinimumPrice { get; set; }
    public decimal MaximumPrice { get; set; }
    public int StockQuantity { get; set; }

    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }

    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
}
