using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Receivables.DTOs;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Receivables.Controllers;

[ApiController]
[Route("api/receivables")]
public class ReceivablesController(ReceivablesService receivables, ICurrentUser currentUser) : ControllerBase
{
    // Sellers see their own customers' credit unless they ask for all (FR-NT-02)
    [HttpGet]
    public Task<PagedResult<CreditSaleDto>> List([FromQuery] CreditQuery query, CancellationToken ct) => receivables.ListAsync(query, ct);

    [HttpGet("aging")]
    public Task<AgingReport> Aging([FromQuery] bool mine = false, CancellationToken ct = default) =>
        receivables.AgingAsync(mine || !currentUser.IsManagerOrAdmin ? currentUser.Id : null, ct);

    [HttpGet("collection-list")]
    public Task<IReadOnlyList<CollectionItem>> CollectionList([FromQuery] bool overdueOnly = false, [FromQuery] bool mine = false, CancellationToken ct = default) =>
        receivables.CollectionListAsync(overdueOnly, mine ? currentUser.Id : null, ct);

    [HttpPost("{id:int}/write-off"), Authorize(Roles = AppRoles.Admin)]
    public async Task<IActionResult> WriteOff(int id, WriteOffRequest request, CancellationToken ct)
    {
        await receivables.WriteOffAsync(id, request.Reason, ct);
        return NoContent();
    }

    [HttpPut("{id:int}/promise")]
    public async Task<IActionResult> Promise(int id, PromiseRequest request, CancellationToken ct)
    {
        await receivables.SetPromiseAsync(id, request.PromiseToPayDate, ct);
        return NoContent();
    }

    [HttpGet("/api/customer-payments/{id:int}")]
    public Task<PaymentDto> Payment(int id, CancellationToken ct) => receivables.GetPaymentAsync(id, ct);

    [HttpPost("/api/customer-payments/{id:int}/reverse"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<PaymentDto> Reverse(int id, ReverseRequest request, CancellationToken ct) => receivables.ReversePaymentAsync(id, request.Reason, ct);
}
