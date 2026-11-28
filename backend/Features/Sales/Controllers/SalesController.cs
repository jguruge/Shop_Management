using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Sales.DTOs;
using ShopManagement.Api.Features.Sales.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Sales.Controllers;

[ApiController]
[Route("api/sales")]
public class SalesController(SalesService sales, ReceiptService receipts) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<SaleListItem>> List([FromQuery] SaleQuery query, CancellationToken ct) => sales.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<SaleDetail> Get(int id, CancellationToken ct) => sales.GetAsync(id, ct);

    [HttpPost]
    public Task<SaleDetail> Create(CreateSaleRequest request, CancellationToken ct) => sales.CreateAsync(request, ct);

    [HttpPost("{id:int}/void"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<SaleDetail> Void(int id, VoidRequest request, CancellationToken ct) => sales.VoidAsync(id, request.Reason, ct);

    [HttpPost("{id:int}/returns"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ReturnResult> Return(int id, ReturnRequest request, CancellationToken ct) => sales.ReturnAsync(id, request, ct);

    [HttpGet("{id:int}/receipt.pdf")]
    public async Task<IActionResult> Receipt(int id, [FromQuery] string format = "80mm", CancellationToken ct = default) =>
        File(await receipts.SaleReceiptAsync(id, format, ct), "application/pdf");

    [HttpGet("/api/customer-payments/{id:int}/receipt.pdf")]
    public async Task<IActionResult> PaymentReceipt(int id, CancellationToken ct) =>
        File(await receipts.PaymentReceiptAsync(id, ct), "application/pdf");
}
