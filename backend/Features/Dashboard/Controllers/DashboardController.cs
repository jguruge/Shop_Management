using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Dashboard.DTOs;
using ShopManagement.Api.Features.Dashboard.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Dashboard.Controllers;

[ApiController]
[Route("api/dashboard")]
public class DashboardController(DashboardService dashboard) : ControllerBase
{
    [HttpGet("business"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<BusinessDashboard> Business([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        dashboard.BusinessAsync(from ?? ShopClock.Today.AddDays(-29), to ?? ShopClock.Today, ct);

    [HttpGet("profit"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProfitDashboard> Profit([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, [FromQuery] string? period,
        [FromQuery] int? productId, [FromQuery] int? categoryId, CancellationToken ct) =>
        dashboard.ProfitAsync(from ?? ShopClock.Today.AddDays(-29), to ?? ShopClock.Today, period, productId, categoryId, ct);

    [HttpGet("customers"),Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<CustomerDashboard> Customers([FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct) =>
        dashboard.CustomersAsync(from ?? ShopClock.Today.AddDays(-89), to ?? ShopClock.Today, ct);

    [HttpGet("me")]
    public Task<SellerDashboard> Me(CancellationToken ct) => dashboard.SellerAsync(ct);
}
