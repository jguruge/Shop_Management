using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Notifications.DTOs;
using ShopManagement.Api.Features.Notifications.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Notifications.Controllers;

[ApiController]
[Route("api/notifications")]
public class NotificationsController(NotificationService notifications, ICurrentUser currentUser) : ControllerBase
{
    [HttpGet]
    public Task<NotificationList> List([FromQuery] bool unreadOnly, CancellationToken ct) =>
        notifications.ListAsync(currentUser.RequireId(), unreadOnly, ct);

    [HttpPost("{id:int}/read")]
    public async Task<IActionResult> Read(int id, CancellationToken ct)
    {
        await notifications.MarkReadAsync(currentUser.RequireId(), id, ct);
        return NoContent();
    }

    [HttpPost("read-all")]
    public async Task<IActionResult> ReadAll(CancellationToken ct)
    {
        await notifications.MarkReadAsync(currentUser.RequireId(), null, ct);
        return NoContent();
    }
}

[ApiController]
[Route("api/weekly-alerts")]
public class WeeklyAlertsController(WeeklyAlertService alerts, BulkReminderService reminders, SettingsService settings) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<WeeklyAlertSummary>> List(CancellationToken ct) => alerts.ListAsync(ct);

    [HttpGet("latest")]
    public async Task<ActionResult<WeeklyAlertDetail>> Latest(CancellationToken ct) =>
        await alerts.LatestAsync(ct) is { } alert ? alert : NoContent();

    [HttpGet("{id:int}")]
    public Task<WeeklyAlertDetail> Get(int id, CancellationToken ct) => alerts.GetAsync(id, ct);

    // Generates the alert for the most recent week end now (if it isn't there yet)
    [HttpPost("run"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<WeeklyAlertDetail> Run(CancellationToken ct)
    {
        var app = await settings.GetAsync(ct);
        var weekEnd = WeeklyAlertService.LastScheduledWeekEnd(app.WeeklyAlert, ShopClock.LocalNow) ?? ShopClock.Today;
        var alert = await alerts.GenerateAsync(weekEnd, ct);
        return await alerts.GetAsync(alert.Id, ct);
    }

    [HttpPost("{id:int}/send-reminders"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<BulkReminderResult> SendReminders(int id, [FromQuery] string language = "en", CancellationToken ct = default) =>
        reminders.SendAsync(id, language, ct);
}
