using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Customers.Services;
using ShopManagement.Api.Features.Notifications.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Notifications.Services;

// srs/12 §12.1: end-of-week list of customers who took goods on credit and have not paid
public class WeeklyAlertService(AppDbContext db, SettingsService settings, NotificationService notifications, ICurrentUser currentUser)
{
    private static readonly CreditStatus[] Open = [CreditStatus.Unpaid, CreditStatus.PartiallyPaid];

    // The most recent scheduled week end (e.g. Saturday 18:00) at or before now, as a local date
    public static DateOnly? LastScheduledWeekEnd(WeeklyAlertSettings s, DateTime localNow)
    {
        var date = DateOnly.FromDateTime(localNow);
        for (var i = 0; i < 7; i++)
        {
            var candidate = date.AddDays(-i);
            if (candidate.DayOfWeek != s.Day) continue;
            var at = candidate.ToDateTime(new TimeOnly(s.Hour, s.Minute));
            return at <= localNow ? candidate : candidate.AddDays(-7);
        }
        return null;
    }

    // FR-NT-01/04: one alert per week; safe to call repeatedly
    public async Task<WeeklyUnpaidAlert> GenerateAsync(DateOnly weekEnding, CancellationToken ct)
    {
        var existing = await db.WeeklyUnpaidAlerts.FirstOrDefaultAsync(a => a.WeekEnding == weekEnding, ct);
        if (existing is not null) return existing;

        var app = await settings.GetAsync(ct);
        var cutoff = ShopClock.StartOfDayUtc(weekEnding.AddDays(1));
        var olderThan = ShopClock.StartOfDayUtc(weekEnding.AddDays(-app.WeeklyAlert.IncludeNotDueOlderThanDays + 1));

        var credits = await db.CreditSales.AsNoTracking()
            .Where(c => Open.Contains(c.Status) && c.Balance > 0 && c.Sale.SaleDate < cutoff &&
                        (c.DueDate <= weekEnding || c.Sale.SaleDate < olderThan))
            .Select(c => new { c.CustomerId, c.Balance, c.DueDate, c.Sale.SaleDate, c.Sale.SellerId })
            .ToListAsync(ct);

        var ids = credits.Select(c => c.CustomerId).Distinct().ToList();
        var lastPayments = await db.CustomerPayments.AsNoTracking()
            .Where(p => ids.Contains(p.CustomerId) && p.Status == RecordStatus.Active)
            .GroupBy(p => p.CustomerId).Select(g => new { g.Key, Last = g.Max(p => p.PaymentDate) })
            .ToDictionaryAsync(x => x.Key, x => (DateTime?)x.Last, ct);

        var alert = new WeeklyUnpaidAlert { WeekEnding = weekEnding };
        foreach (var g in credits.GroupBy(c => c.CustomerId))
        {
            alert.Lines.Add(new WeeklyUnpaidAlertLine
            {
                CustomerId = g.Key,
                Outstanding = g.Sum(c => c.Balance),
                Overdue = g.Where(c => c.DueDate <= weekEnding).Sum(c => c.Balance),
                OldestUnpaidDate = ShopClock.LocalDate(g.Min(c => c.SaleDate)),
                LastPaymentDate = lastPayments.GetValueOrDefault(g.Key),
                SellerIds = g.Select(c => c.SellerId).Distinct().ToList()
            });
        }
        alert.CustomerCount = alert.Lines.Count;
        alert.TotalOutstanding = alert.Lines.Sum(l => l.Outstanding);
        alert.TotalOverdue = alert.Lines.Sum(l => l.Overdue);
        db.WeeklyUnpaidAlerts.Add(alert);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Another instance generated it first
            db.ChangeTracker.Clear();
            return await db.WeeklyUnpaidAlerts.FirstAsync(a => a.WeekEnding == weekEnding, ct);
        }

        // Admins and Managers get the whole list; each Seller gets their own customers
        var link = $"/receivables/weekly/{alert.Id}";
        var title = $"Weekly unpaid customers — week ending {weekEnding:ddd d MMM yyyy}";
        await notifications.NotifyRolesAsync([Role.Admin, Role.Manager], NotificationTypes.WeeklyUnpaid, title,
            $"{alert.CustomerCount} customers · LKR {alert.TotalOutstanding:N2} outstanding · LKR {alert.TotalOverdue:N2} overdue", link, ct);

        var sellers = await db.Users.Where(u => u.IsActive && u.Role.Name == Role.Cashier).Select(u => u.Id).ToListAsync(ct);
        foreach (var sellerId in sellers)
        {
            var mine = alert.Lines.Where(l => l.SellerIds.Contains(sellerId)).ToList();
            if (mine.Count == 0) continue;
            await notifications.NotifyUserAsync(sellerId, NotificationTypes.WeeklyUnpaid, title,
                $"{mine.Count} of your customers · LKR {mine.Sum(l => l.Outstanding):N2} outstanding", link, ct);
        }
        return alert;
    }

    public async Task<IReadOnlyList<WeeklyAlertSummary>> ListAsync(CancellationToken ct) =>
        await db.WeeklyUnpaidAlerts.AsNoTracking().OrderByDescending(a => a.WeekEnding).Take(104)
            .Select(a => new WeeklyAlertSummary(a.Id, a.WeekEnding, a.CustomerCount, a.TotalOutstanding, a.TotalOverdue, a.GeneratedAt))
            .ToListAsync(ct);

    public async Task<WeeklyAlertDetail?> LatestAsync(CancellationToken ct)
    {
        var id = await db.WeeklyUnpaidAlerts.OrderByDescending(a => a.WeekEnding).Select(a => (int?)a.Id).FirstOrDefaultAsync(ct);
        return id is null ? null : await GetAsync(id.Value, ct);
    }

    public async Task<WeeklyAlertDetail> GetAsync(int id, CancellationToken ct)
    {
        var alert = await db.WeeklyUnpaidAlerts.AsNoTracking().Include(a => a.Lines).ThenInclude(l => l.Customer)
            .FirstOrDefaultAsync(a => a.Id == id, ct) ?? throw new NotFoundException("Weekly alert", id);

        // FR-NT-02: Sellers only see lines for customers they sold to on credit
        var lines = currentUser.IsManagerOrAdmin ? alert.Lines.ToList()
            : alert.Lines.Where(l => l.SellerIds.Contains(currentUser.RequireId())).ToList();

        var ids = lines.Select(l => l.CustomerId).ToList();
        var openCredits = await db.CreditSales.AsNoTracking()
            .Where(c => ids.Contains(c.CustomerId) && Open.Contains(c.Status) && c.Balance > 0)
            .Select(c => new { c.CustomerId, c.Balance, Products = c.Sale.Items.Select(i => (i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item") + " × " + i.Quantity).ToList() })
            .ToListAsync(ct);

        var result = lines.Select(l =>
        {
            var mine = openCredits.Where(c => c.CustomerId == l.CustomerId).ToList();
            return new WeeklyAlertLineDto(l.CustomerId, l.Customer.Name, l.Customer.Mobile, l.Outstanding, l.Overdue, l.OldestUnpaidDate,
                alert.WeekEnding.DayNumber - l.OldestUnpaidDate.DayNumber, l.LastPaymentDate, mine.Sum(c => c.Balance),
                mine.SelectMany(c => c.Products).Distinct().Take(20).ToList());
        }).OrderByDescending(l => l.Overdue).ThenByDescending(l => l.Outstanding).ToList();

        return new WeeklyAlertDetail(alert.Id, alert.WeekEnding, result.Count, result.Sum(l => l.Outstanding), result.Sum(l => l.Overdue),
            alert.GeneratedAt, result);
    }
}

// FR-NT-10: SMS reminders to every customer still owing on the alert
public class BulkReminderService(WeeklyAlertService alerts, CustomerService customers)
{
    public async Task<BulkReminderResult> SendAsync(int alertId, string language, CancellationToken ct)
    {
        var alert = await alerts.GetAsync(alertId, ct);
        int sent = 0, failed = 0;
        foreach (var line in alert.Lines.Where(l => l.CurrentOutstanding > 0))
        {
            var log = await customers.SendReminderAsync(line.CustomerId, new Customers.DTOs.SendReminderRequest(ReminderChannel.Sms, language), ct);
            if (log.Status.StartsWith("Failed")) failed++; else sent++;
        }
        return new BulkReminderResult(sent, failed);
    }
}
