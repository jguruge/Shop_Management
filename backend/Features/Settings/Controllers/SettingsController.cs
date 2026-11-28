using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Settings;

namespace ShopManagement.Api.Features.Settings.Controllers;

[ApiController]
[Route("api/settings")]
public class SettingsController(SettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<AppSettings> Get(CancellationToken ct) => settings.GetAsync(ct);

    [HttpPut]
    [Authorize(Roles = AppRoles.Admin)]
    public Task<AppSettings> Save(AppSettings value, CancellationToken ct) => settings.SaveAsync(value, ct);
}
