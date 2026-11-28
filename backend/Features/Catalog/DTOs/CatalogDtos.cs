using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Catalog.DTOs;

public record CategoryDto(int Id, string Name, string? Description, int? ParentId, int DisplayOrder, bool IsActive,
    int ProductCount, IReadOnlyList<CategoryDto> Children);

public record SaveCategoryRequest([Required, StringLength(100)] string Name, string? Description, int? ParentId,
    int DisplayOrder, bool IsActive = true);

public record AttributeDto(int Id, string Name, string Code, AttributeDataType DataType, string? Unit,
    IReadOnlyList<string> Options, bool IsRequired, bool IsSearchable, bool ShowOnQr, bool ShowOnLabel,
    int DisplayOrder, decimal? MinValue, decimal? MaxValue, string? Pattern, bool IsActive);

public record SaveAttributeRequest(
    [Required, StringLength(100)] string Name,
    string? Code,
    AttributeDataType DataType,
    string? Unit,
    List<string>? Options,
    bool IsRequired,
    bool IsSearchable,
    bool ShowOnQr = true,
    bool ShowOnLabel = false,
    decimal? MinValue = null,
    decimal? MaxValue = null,
    string? Pattern = null,
    bool IsActive = true);

public record ProductTypeDto(int Id, string Name, string? Description, int CategoryId, string CategoryName,
    bool TracksExpiry, bool HasWarranty, bool HasVehicleCompatibility, bool IsActive, int ProductCount,
    IReadOnlyList<AttributeDto> Attributes);

public record SaveProductTypeRequest([Required, StringLength(100)] string Name, string? Description,
    [Range(1, int.MaxValue)] int CategoryId, bool TracksExpiry, bool HasWarranty, bool HasVehicleCompatibility,
    bool IsActive = true);

public record ReorderRequest(List<int> AttributeIds);

public record BrandDto(int Id, string Name, BrandKind Kind, string? Country, bool IsActive);
public record SaveBrandRequest([Required, StringLength(100)] string Name, BrandKind Kind, string? Country, bool IsActive = true);

public record UnitDto(int Id, string Name, string Symbol, bool AllowsDecimal);
public record SaveUnitRequest([Required, StringLength(50)] string Name, [Required, StringLength(10)] string Symbol, bool AllowsDecimal);

public record VehicleDto(int Id, string Make, string Model, int? YearFrom, int? YearTo, string? EngineCode, string? FuelType, string Label);
public record SaveVehicleRequest([Required] string Make, [Required] string Model, int? YearFrom, int? YearTo, string? EngineCode, string? FuelType);

// Configuration › Product creation: the product names registration picks from, per product type
public record ProductCatalogItemDto(int Id, int ProductTypeId, string ProductTypeName, string CategoryName, string Name, string? Code, string? Applications,
    decimal? PackSize, string? PackUnit, decimal? WholesalePrice, decimal? RetailPrice, bool IsActive, string? Source, bool Registered, int? FilterCatalogItemId);

public record SaveProductCatalogItemRequest(
    [Range(1, int.MaxValue)] int ProductTypeId,
    [Required, StringLength(200)] string Name,
    [StringLength(60)] string? Code,
    [StringLength(2000)] string? Applications,
    [Range(0, double.MaxValue)] decimal? PackSize,
    [StringLength(20)] string? PackUnit,
    [Range(0, double.MaxValue)] decimal? WholesalePrice,
    [Range(0, double.MaxValue)] decimal? RetailPrice,
    bool IsActive = true);

public record ProductCatalogTypeCount(int ProductTypeId, int Count);

// Bearing / Joint finder: a part number gives the vehicles it fits; a vehicle gives the parts that fit it
public record FinderProductDto(int Id, string Name, string Sku, decimal Stock, string? Unit, decimal SellingPrice);
public record CatalogFinderItem(int Id, string Name, string? Code, string? Brand, string Group, string? Applications, IReadOnlyList<FinderProductDto> Products);
public record FinderGroupCount(string Group, int Count);
