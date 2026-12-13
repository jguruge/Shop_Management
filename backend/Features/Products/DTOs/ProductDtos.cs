using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Products.DTOs;

public enum StockStatus { InStock, Low, Out }

public class ProductQuery : PageQuery
{
    public int? CategoryId { get; set; }
    public int? ProductTypeId { get; set; }
    public int? BrandId { get; set; }
    // e.g. unitIds=4 (loose litres) or unitIds=5&unitIds=6 (cans and bottles)
    public List<int> UnitIds { get; set; } = [];
    public int? VehicleId { get; set; }
    public StockStatus? StockStatus { get; set; }
    public ProductStatus? Status { get; set; }
    // Searchable attribute filter, e.g. attributeId=12&attributeValue=5W-30
    public int? AttributeId { get; set; }
    public string? AttributeValue { get; set; }
    public string? Sort { get; set; }
}

public record ProductListItem(int Id, string Sku, string Name, string? Brand, string? Category, string? ProductType,
    string? Unit, decimal StockQuantity, decimal ReorderLevel, StockStatus StockStatus, decimal SellingPrice,
    decimal? MinSellingPrice, decimal? GaragePrice, decimal? CostPrice, decimal? MarginPercent, string? ShelfLocation,
    ProductStatus Status, bool HasPhoto, string QrCode, IReadOnlyList<SellUnitDto> SellUnits);

public record ProductAttributeDto(int AttributeId, string Name, string Code, AttributeDataType DataType, string? Unit,
    string? Value, bool ShowOnQr, bool ShowOnLabel, bool IsActive);

public record PartNumberDto(string PartNumber, PartNumberKind Kind);

public record PriceRangeDto(decimal Min, decimal Max, decimal? Garage, bool IsFixed);

public record SellUnitDto(int Id, string Label, decimal Factor, decimal SellingPrice, decimal? MinSellingPrice, decimal? UnitCost);

public record SellUnitInput(int? Id, [Required, StringLength(30)] string Label, decimal Factor, decimal SellingPrice, decimal? MinSellingPrice);

public record LastPurchaseDto(string Supplier, DateOnly Date, decimal? UnitCost, string InvoiceNo);

public record LastSaleDto(int SaleId, string SaleNo, DateTime Date, decimal Quantity, decimal UnitPrice, string? Customer);

public record PriceHistoryDto(string Field, decimal? OldValue, decimal? NewValue, string? Reason, DateTime ChangedAt, string? ChangedBy);

public record ProductDetail(
    int Id, string Sku, string Name, string? Barcode, string? Description, ProductStatus Status,
    int? ProductTypeId, string? ProductType, int? CategoryId, string? Category, int? BrandId, string? Brand,
    int? UnitId, string? Unit, string? UnitSymbol, bool UnitAllowsDecimal, int? SupplierId, string? Supplier, FilterCatalogItemDto? Filter,
    string? PurchaseUnitName, decimal? PurchaseUnitFactor,
    decimal? CostPrice, decimal SellingPrice, decimal? MinSellingPrice, decimal? GaragePrice, decimal? MarginPercent,
    PriceRangeDto PriceRange, bool IsTaxable,
    decimal StockQuantity, decimal ReorderLevel, decimal ReorderQuantity, StockStatus StockStatus, string? ShelfLocation,
    int? WarrantyMonths, bool TracksExpiry, bool HasVehicleCompatibility,
    string QrCode, string QrUrl, bool HasPhoto,
    IReadOnlyList<ProductAttributeDto> Attributes, IReadOnlyList<PartNumberDto> PartNumbers, IReadOnlyList<VehicleDto> Vehicles,
    IReadOnlyList<SellUnitDto> SellUnits,
    LastPurchaseDto? LastPurchase, IReadOnlyList<LastSaleDto> RecentSales, DateTime CreatedAt, int? ProductCatalogItemId = null);

public record PartNumberInput([Required] string PartNumber, PartNumberKind Kind = PartNumberKind.Oem);

public record SaveProductRequest
{
    [Required, StringLength(200)] public string Name { get; init; } = "";
    [StringLength(30)] public string? Sku { get; init; }
    [StringLength(50)] public string? Barcode { get; init; }
    public string? Description { get; init; }
    public ProductStatus Status { get; init; } = ProductStatus.Active;
    public int? ProductTypeId { get; init; }
    public int? CategoryId { get; init; }
    public int? BrandId { get; init; }
    public int? UnitId { get; init; }
    public int? SupplierId { get; init; }
    // Filters: the price-list entry (gives the vehicles it fits)
    public int? FilterCatalogItemId { get; init; }
    // Product creation: the listed name this product was picked from
    public int? ProductCatalogItemId { get; init; }
    public string? PurchaseUnitName { get; init; }
    public decimal? PurchaseUnitFactor { get; init; }
    [Range(0, double.MaxValue)] public decimal CostPrice { get; init; }
    [Range(0, double.MaxValue)] public decimal SellingPrice { get; init; }
    public decimal? MinSellingPrice { get; init; }
    public decimal? GaragePrice { get; init; }
    public bool IsTaxable { get; init; }
    public decimal ReorderLevel { get; init; }
    public decimal ReorderQuantity { get; init; }
    public string? ShelfLocation { get; init; }
    public int? WarrantyMonths { get; init; }
    public Dictionary<int, string?> Attributes { get; init; } = [];
    public List<PartNumberInput> PartNumbers { get; init; } = [];
    public List<int> VehicleIds { get; init; } = [];
    // Create only (FR-PR-13)
    public decimal? OpeningStock { get; init; }
    // e.g. the supplier invoice the opening stock and cost came from
    public string? OpeningReference { get; init; }
    public List<SellUnitInput> SellUnits { get; init; } = [];
    // Allow a product-type change that drops attribute values (FR-PR-14)
    public bool ConfirmTypeChange { get; init; }
    public string? PriceChangeReason { get; init; }
}

public record DuplicateCandidate(int Id, string Sku, string Name, string Reason);

public record BulkPriceUpdateRequest(int? CategoryId, int? BrandId, int? ProductTypeId, decimal? Percent, decimal? Amount,
    bool ApplyToMinPrice, decimal RoundTo = 1, string? Reason = null);

public record ImportRow(int Row, string? Name, string? Error, int? ProductId);
public record ImportResult(int Created, int Failed, IReadOnlyList<ImportRow> Rows, bool DryRun);

// QR scan screen (srs/06 §6.3): price card first, then details, filtered by role
public record QrScanResult(
    int ProductId, string Name, string Sku, string QrCode, ProductStatus Status, bool HasPhoto,
    decimal SellingPrice, PriceRangeDto PriceRange, decimal? CostPrice, decimal? MarginPercent,
    decimal StockQuantity, string? UnitSymbol, StockStatus StockStatus, string? ShelfLocation,
    ProductDetail Details);

public record PublicQrResult(string Name, string? Brand, decimal SellingPrice, string? UnitSymbol, bool HasPhoto,
    IReadOnlyList<ProductAttributeDto> Attributes, string ShopName, string? ShopPhone);

public record LabelRequest(List<LabelItem> Items, string Size = "50x30", bool? ShowPrice = null, bool? ShowDescription = null);
public record LabelItem(int ProductId, int Copies = 1);

// ---------- Filter catalogue (makers' price lists with vehicle applications) ----------

public record FilterProductDto(int Id, string Name, string Sku, decimal Stock, string? Unit, decimal SellingPrice, ProductStatus Status);

public record FilterCatalogItemDto(int Id, string Brand, FilterKind Kind, string PartNo, string? MakerNo, string? CrossReference,
    string MakeGroup, string Applications, decimal? ListPrice, string Source, IReadOnlyList<FilterProductDto> Products);

public record FilterMakeDto(string Make, int Count);

public class FilterCatalogQuery : PageQuery
{
    public FilterKind? Kind { get; set; }
    public string? Make { get; set; }
}

// ---------- Price list for customers / suppliers (Generate price list) ----------

// Columns: sku, brand, type, category, unit, description, min, max, garage, cost (the item name is always printed)
public record PriceSheetRequest(
    List<int> ProductIds,
    [StringLength(120)] string? Title,
    DateOnly? IssueDate,
    DateOnly? ValidUntil,
    [StringLength(1000)] string? Notes,
    List<string>? Columns,
    // "type", "category" or "none"
    string? GroupBy);
