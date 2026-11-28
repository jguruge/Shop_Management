using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Inventory.DTOs;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Inventory.Controllers;

[ApiController]
[Route("api/inventory")]
public class InventoryController(InventoryService inventory) : ControllerBase
{
    [HttpGet("movements")]
    public Task<PagedResult<StockMovementDto>> Movements([FromQuery] MovementQuery query, CancellationToken ct) =>
        inventory.MovementsAsync(query, ct);

    [HttpPost("adjustments"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<StockMovementDto> Adjust(AdjustmentRequest request, CancellationToken ct) => inventory.AdjustAsync(request, ct);

    [HttpGet("reorder-suggestions"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<IReadOnlyList<ReorderSuggestion>> Reorder(CancellationToken ct) => inventory.ReorderSuggestionsAsync(ct);

    [HttpGet("valuation"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<IReadOnlyList<ValuationRow>> Valuation([FromQuery] string groupBy = "category", CancellationToken ct = default) =>
        inventory.ValuationAsync(groupBy, ct);
}
