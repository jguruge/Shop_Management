namespace ShopManagement.Api.Domain;

// A product name the shop can register, listed under its product type (Configuration › Product creation),
// e.g. "CX Delo Gold Ultra 15W-40 (5L)" under "Caltex - Heavy Duty Diesel Engine Oils"
public class ProductCatalogItem : BaseEntity
{
    public int ProductTypeId { get; set; }
    public ProductType ProductType { get; set; } = null!;
    public required string Name { get; set; }
    // Supplier's material code, e.g. 500574397
    public string? Code { get; set; }
    // Vehicles it fits, as the price list words them, e.g. "TOYOTA HIACE 113 AC"
    public string? Applications { get; set; }
    public decimal? PackSize { get; set; }
    public string? PackUnit { get; set; }
    public decimal? WholesalePrice { get; set; }
    public decimal? RetailPrice { get; set; }
    public bool IsActive { get; set; } = true;
    // Oil filters: the Sakura price-list entry it comes from (gives the vehicles it fits)
    public int? FilterCatalogItemId { get; set; }
    public FilterCatalogItem? FilterCatalogItem { get; set; }
    // Where it came from, e.g. the price list it was loaded from
    public string? Source { get; set; }
}
