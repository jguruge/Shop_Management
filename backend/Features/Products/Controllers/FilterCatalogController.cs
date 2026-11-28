using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Products.Services;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Products.Controllers;

[ApiController]
[Route("api/filter-catalog")]
public class FilterCatalogController(FilterCatalogService filters) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<FilterCatalogItemDto>> Search([FromQuery] FilterCatalogQuery query, CancellationToken ct) => filters.SearchAsync(query, ct);

    [HttpGet("makes")]
    public Task<IReadOnlyList<FilterMakeDto>> Makes([FromQuery] FilterKind? kind, CancellationToken ct) => filters.MakesAsync(kind, ct);

    [HttpGet("{id:int}")]
    public Task<FilterCatalogItemDto> Get(int id, CancellationToken ct) => filters.GetAsync(id, ct);
}
