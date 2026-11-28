using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Catalog.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Catalog.Controllers;

[ApiController]
[Route("api/categories")]
public class CategoriesController(CategoryService categories) : ControllerBase
{
    [HttpGet("tree")]
    public Task<IReadOnlyList<CategoryDto>> Tree([FromQuery] bool includeInactive, CancellationToken ct) =>
        categories.TreeAsync(includeInactive, ct);

    [HttpPost, Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<object> Create(SaveCategoryRequest request, CancellationToken ct) =>
        new { id = await categories.SaveAsync(null, request, ct) };

    [HttpPut("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<object> Update(int id, SaveCategoryRequest request, CancellationToken ct) =>
        new { id = await categories.SaveAsync(id, request, ct) };

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await categories.DeleteAsync(id, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/product-types")]
public class ProductTypesController(ProductTypeService types) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<ProductTypeDto>> List([FromQuery] bool includeInactive, CancellationToken ct) =>
        types.ListAsync(includeInactive, ct);

    [HttpGet("{id:int}")]
    public Task<ProductTypeDto> Get(int id, CancellationToken ct) => types.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductTypeDto> Create(SaveProductTypeRequest request, CancellationToken ct) => types.SaveAsync(null, request, ct);

    [HttpPut("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductTypeDto> Update(int id, SaveProductTypeRequest request, CancellationToken ct) => types.SaveAsync(id, request, ct);

    [HttpPost("{id:int}/clone"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductTypeDto> Clone(int id, CancellationToken ct) => types.CloneAsync(id, ct);

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await types.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("{id:int}/attributes"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<AttributeDto> AddAttribute(int id, SaveAttributeRequest request, CancellationToken ct) =>
        types.SaveAttributeAsync(id, null, request, ct);

    [HttpPut("{id:int}/attributes/{attributeId:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<AttributeDto> UpdateAttribute(int id, int attributeId, SaveAttributeRequest request, CancellationToken ct) =>
        types.SaveAttributeAsync(id, attributeId, request, ct);

    [HttpDelete("{id:int}/attributes/{attributeId:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteAttribute(int id, int attributeId, CancellationToken ct)
    {
        await types.DeleteAttributeAsync(id, attributeId, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/attributes/order"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Reorder(int id, ReorderRequest request, CancellationToken ct)
    {
        await types.ReorderAsync(id, request.AttributeIds, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api")]
public class ReferenceDataController(ReferenceDataService reference) : ControllerBase
{
    [HttpGet("brands")]
    public Task<IReadOnlyList<BrandDto>> Brands(CancellationToken ct) => reference.BrandsAsync(ct);

    [HttpPost("brands"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<BrandDto> CreateBrand(SaveBrandRequest request, CancellationToken ct) => reference.SaveBrandAsync(null, request, ct);

    [HttpPut("brands/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<BrandDto> UpdateBrand(int id, SaveBrandRequest request, CancellationToken ct) => reference.SaveBrandAsync(id, request, ct);

    [HttpDelete("brands/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteBrand(int id, CancellationToken ct) { await reference.DeleteBrandAsync(id, ct); return NoContent(); }

    [HttpGet("units")]
    public Task<IReadOnlyList<UnitDto>> Units(CancellationToken ct) => reference.UnitsAsync(ct);

    [HttpPost("units"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<UnitDto> CreateUnit(SaveUnitRequest request, CancellationToken ct) => reference.SaveUnitAsync(null, request, ct);

    [HttpPut("units/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<UnitDto> UpdateUnit(int id, SaveUnitRequest request, CancellationToken ct) => reference.SaveUnitAsync(id, request, ct);

    [HttpDelete("units/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteUnit(int id, CancellationToken ct) { await reference.DeleteUnitAsync(id, ct); return NoContent(); }

    [HttpGet("vehicles")]
    public Task<IReadOnlyList<VehicleDto>> Vehicles([FromQuery] string? search, CancellationToken ct) => reference.VehiclesAsync(search, ct);

    [HttpPost("vehicles"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<VehicleDto> CreateVehicle(SaveVehicleRequest request, CancellationToken ct) => reference.SaveVehicleAsync(null, request, ct);

    [HttpPut("vehicles/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<VehicleDto> UpdateVehicle(int id, SaveVehicleRequest request, CancellationToken ct) => reference.SaveVehicleAsync(id, request, ct);

    [HttpDelete("vehicles/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteVehicle(int id, CancellationToken ct) { await reference.DeleteVehicleAsync(id, ct); return NoContent(); }
}

[ApiController]
[Route("api/product-catalog")]
public class ProductCatalogController(ProductCatalogService catalog, CatalogFinderService finder) : ControllerBase
{
    // family: "bearings", "joints" or "washers"
    [HttpGet("finder/{family}")]
    public Task<PagedResult<CatalogFinderItem>> Find(string family, [FromQuery] string? search, [FromQuery] string? group, CancellationToken ct,
        [FromQuery] int page = 1, [FromQuery] int pageSize = 25) => finder.SearchAsync(family, search, group, page, pageSize, ct);

    [HttpGet("finder/{family}/groups")]
    public Task<IReadOnlyList<FinderGroupCount>> FinderGroups(string family, CancellationToken ct) => finder.GroupsAsync(family, ct);

    [HttpGet]
    public Task<PagedResult<ProductCatalogItemDto>> List([FromQuery] int? categoryId, [FromQuery] int? productTypeId, [FromQuery] string? search, [FromQuery] bool includeInactive, [FromQuery] bool notRegistered,
        CancellationToken ct, [FromQuery] int page = 1, [FromQuery] int pageSize = 50) =>
        catalog.ListAsync(categoryId, productTypeId, search, includeInactive, notRegistered, page, pageSize, ct);

    [HttpGet("counts")]
    public Task<IReadOnlyList<ProductCatalogTypeCount>> Counts(CancellationToken ct) => catalog.CountsAsync(ct);

    [HttpGet("{id:int}")]
    public Task<ProductCatalogItemDto> Get(int id, CancellationToken ct) => catalog.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductCatalogItemDto> Create(SaveProductCatalogItemRequest request, CancellationToken ct) => catalog.SaveAsync(null, request, ct);

    [HttpPut("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductCatalogItemDto> Update(int id, SaveProductCatalogItemRequest request, CancellationToken ct) => catalog.SaveAsync(id, request, ct);

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await catalog.DeleteAsync(id, ct); return NoContent(); }
}
