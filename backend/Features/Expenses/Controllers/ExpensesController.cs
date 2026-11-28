using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Expenses.DTOs;
using ShopManagement.Api.Features.Expenses.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Expenses.Controllers;

[ApiController]
[Route("api")]
public class ExpensesController(ExpenseService expenses, CashSessionService cash) : ControllerBase
{
    [HttpGet("expense-types")]
    public Task<IReadOnlyList<ExpenseTypeDto>> Types(CancellationToken ct) => expenses.TypesAsync(ct);

    [HttpPost("expense-types"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ExpenseTypeDto> CreateType(SaveExpenseTypeRequest request, CancellationToken ct) => expenses.SaveTypeAsync(null, request, ct);

    [HttpPut("expense-types/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ExpenseTypeDto> UpdateType(int id, SaveExpenseTypeRequest request, CancellationToken ct) => expenses.SaveTypeAsync(id, request, ct);

    [HttpDelete("expense-types/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteType(int id, CancellationToken ct) { await expenses.DeleteTypeAsync(id, ct); return NoContent(); }

    [HttpGet("expenses")]
    public Task<PagedResult<ExpenseDto>> List([FromQuery] ExpenseQuery query, CancellationToken ct) => expenses.ListAsync(query, ct);

    [HttpPost("expenses")]
    public Task<ExpenseDto> Create(SaveExpenseRequest request, CancellationToken ct) => expenses.SaveAsync(null, request, ct);

    [HttpPut("expenses/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ExpenseDto> Update(int id, SaveExpenseRequest request, CancellationToken ct) => expenses.SaveAsync(id, request, ct);

    [HttpDelete("expenses/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await expenses.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpPost("expenses/{id:int}/receipt")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> UploadReceipt(int id, IFormFile file, CancellationToken ct)
    {
        await expenses.SaveReceiptAsync(id, file, ct);
        return NoContent();
    }

    [HttpGet("expenses/{id:int}/receipt")]
    public async Task<IActionResult> Receipt(int id, CancellationToken ct) =>
        await expenses.OpenReceiptAsync(id, ct) is { } r ? File(r.Item1, r.Item2) : NotFound();

    [HttpGet("cash-sessions/current")]
    public async Task<ActionResult<CashSessionDto>> Current(CancellationToken ct) =>
        await cash.CurrentAsync(ct) is { } s ? s : NoContent();

    [HttpGet("cash-sessions")]
    public Task<IReadOnlyList<CashSessionDto>> Sessions([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        cash.ListAsync(from, to, ct);

    [HttpPost("cash-sessions/open")]
    public Task<CashSessionDto> Open(OpenSessionRequest request, CancellationToken ct) => cash.OpenAsync(request, ct);

    [HttpPost("cash-sessions/{id:int}/movements")]
    public Task<CashSessionDto> Movement(int id, CashMovementRequest request, CancellationToken ct) => cash.AddMovementAsync(id, request, ct);

    [HttpPost("cash-sessions/{id:int}/close")]
    public Task<CashSessionDto> Close(int id, CloseSessionRequest request, CancellationToken ct) => cash.CloseAsync(id, request, ct);
}
