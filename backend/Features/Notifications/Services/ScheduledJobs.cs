using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Notifications.Services;

// Checks every few minutes; each job runs at most once per period (JobRuns) and catches up after downtime (FR-NT-05)
public class ScheduledJobs(IServiceScopeFactory scopes, ILogger<ScheduledJobs> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(10), stoppingToken);
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = scopes.CreateScope();
                    await RunDueJobsAsync(scope.ServiceProvider, stoppingToken);
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    logger.LogError(ex, "Scheduled jobs failed");
                }
                await Task.Delay(Interval, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public static async Task RunDueJobsAsync(IServiceProvider services, CancellationToken ct)
    {
        var db = services.GetRequiredService<AppDbContext>();
        var app = await services.GetRequiredService<SettingsService>().GetAsync(ct);
        var now = ShopClock.LocalNow;

        // Weekly unpaid-customer alert
        if (WeeklyAlertService.LastScheduledWeekEnd(app.WeeklyAlert, now) is { } weekEnd &&
            !await db.WeeklyUnpaidAlerts.AnyAsync(a => a.WeekEnding == weekEnd, ct))
        {
            await services.GetRequiredService<WeeklyAlertService>().GenerateAsync(weekEnd, ct);
        }

        // Daily digest at 08:00: low stock and supplier invoices due within 7 days
        if (now.Hour >= 8 && await ClaimAsync(db, "DailyDigest", ShopClock.Today.ToString("yyyy-MM-dd"), ct))
        {
            var notifications = services.GetRequiredService<NotificationService>();
            var low = await db.Products.Where(p => p.Status == ProductStatus.Active && p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel)
                .Select(p => new { p.Name, p.StockQuantity }).ToListAsync(ct);
            if (low.Count > 0)
            {
                var outCount = low.Count(p => p.StockQuantity <= 0);
                await notifications.NotifyRolesAsync([Role.Admin, Role.Manager], NotificationTypes.LowStock,
                    $"{low.Count} products low on stock ({outCount} out of stock)",
                    string.Join(", ", low.Take(8).Select(p => p.Name)) + (low.Count > 8 ? "…" : ""), "/inventory/reorder", ct);
            }

            var dueBy = ShopClock.Today.AddDays(7);
            var due = await db.PurchaseInvoices.Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Credit &&
                                                           i.PaidAmount < i.GrandTotal && i.DueDate <= dueBy)
                .Select(i => i.GrandTotal - i.PaidAmount).ToListAsync(ct);
            if (due.Count > 0)
                await notifications.NotifyRolesAsync([Role.Admin, Role.Manager], NotificationTypes.SupplierDue,
                    $"{due.Count} supplier invoices due within 7 days", $"LKR {due.Sum():N2} to pay", "/purchasing/invoices?unpaid=true", ct);
        }
    }

    private static async Task<bool> ClaimAsync(AppDbContext db, string name, string key, CancellationToken ct)
    {
        if (await db.JobRuns.AnyAsync(j => j.Name == name && j.RunKey == key, ct)) return false;
        db.JobRuns.Add(new JobRun { Name = name, RunKey = key });
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }
}
