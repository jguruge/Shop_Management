namespace ShopManagement.Api.Domain;

public class Product : BaseEntity
{
    public required string Sku { get; set; }
    public required string Name { get; set; }
    public string? Barcode { get; set; }
    public string? Description { get; set; }
    public ProductStatus Status { get; set; } = ProductStatus.Active;

    public int? ProductTypeId { get; set; }
    public ProductType? ProductType { get; set; }
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public int? BrandId { get; set; }
    public Brand? Brand { get; set; }
    public int? UnitId { get; set; }
    public Unit? Unit { get; set; }
    // Who the shop buys this product from
    public int? SupplierId { get; set; }
    public Supplier? Supplier { get; set; }
    // Filters: the price-list entry this product is, which says which vehicles it fits
    public int? FilterCatalogItemId { get; set; }
    public FilterCatalogItem? FilterCatalogItem { get; set; }
    // The Product creation entry this product was registered from
    public int? ProductCatalogItemId { get; set; }
    public ProductCatalogItem? ProductCatalogItem { get; set; }

    // Bought in a bigger pack (e.g. 210 L drum) and sold by the sell unit (litre)
    public string? PurchaseUnitName { get; set; }
    public decimal? PurchaseUnitFactor { get; set; }

    public decimal CostPrice { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal? MinSellingPrice { get; set; }
    public decimal? GaragePrice { get; set; }
    public bool IsTaxable { get; set; }

    // Cached sum of StockMovements, updated in the same transaction as each movement
    public decimal StockQuantity { get; set; }
    public decimal ReorderLevel { get; set; }
    public decimal ReorderQuantity { get; set; }
    public string? ShelfLocation { get; set; }
    public int? WarrantyMonths { get; set; }

    public required string QrCode { get; set; }
    public string? PhotoStorageKey { get; set; }

    public ICollection<ProductAttributeValue> AttributeValues { get; set; } = [];
    public ICollection<ProductPartNumber> PartNumbers { get; set; } = [];
    public ICollection<ProductVehicle> Vehicles { get; set; } = [];
    public ICollection<ProductSellUnit> SellUnits { get; set; } = [];
}

// Extra ways to sell the same stock, e.g. "100 ml" of an oil kept in litres (Factor = 0.1)
public class ProductSellUnit
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Label { get; set; }
    // How many of the product's main unit one of these contains
    public decimal Factor { get; set; }
    public decimal SellingPrice { get; set; }
    public decimal? MinSellingPrice { get; set; }
    public int DisplayOrder { get; set; }
}

public class ProductAttributeValue
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int AttributeDefinitionId { get; set; }
    public AttributeDefinition AttributeDefinition { get; set; } = null!;
    public required string Value { get; set; }
}

public class ProductPartNumber
{
    public int Id { get; set; }
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string PartNumber { get; set; }
    public PartNumberKind Kind { get; set; }
}

public class ProductVehicle
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public int VehicleId { get; set; }
    public Vehicle Vehicle { get; set; } = null!;
}

public class PriceHistory : BaseEntity
{
    public int ProductId { get; set; }
    public Product Product { get; set; } = null!;
    public required string Field { get; set; }
    public decimal? OldValue { get; set; }
    public decimal? NewValue { get; set; }
    public string? Reason { get; set; }
}
