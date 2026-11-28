using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Notifications.DTOs;

namespace ShopManagement.Api.Features.Notifications.Services;

public static class NotificationTypes
{
    public const string WeeklyUnpaid = "WeeklyUnpaid";
    public const string LowStock = "LowStock";
    public const string SupplierDue = "SupplierDue";
    public const string BelowMinimum = "BelowMinimum";
    public const string CreditOverride = "CreditOverride";
}

public class NotificationService(AppDbContext db)
{
    public async Task NotifyRolesAsync(string[] roles, string type, string title, string? body, string? link, CancellationToken ct)
    {
        var users = await db.Users.Where(u => u.IsActive && roles.Contains(u.Role.Name)).Select(u => u.Id).ToListAsync(ct);
        foreach (var id in users) db.Notifications.Add(new Notification { UserId = id, Type = type, Title = title, Body = body, Link = link });
        await db.SaveChangesAsync(ct);
    }

    public async Task NotifyUserAsync(int userId, string type, string title, string? body, string? link, CancellationToken ct)
    {
        db.Notifications.Add(new Notification { UserId = userId, Type = type, Title = title, Body = body, Link = link });
        await db.SaveChangesAsync(ct);
    }

    public async Task<NotificationList> ListAsync(int userId, bool unreadOnly, CancellationToken ct)
    {
        var q = db.Notifications.AsNoTracking().Where(n => n.UserId == userId);
        if (unreadOnly) q = q.Where(n => !n.IsRead);
        var items = await q.OrderByDescending(n => n.CreatedAt).Take(50)
            .Select(n => new NotificationDto(n.Id, n.Type, n.Title, n.Body, n.Link, n.IsRead, n.CreatedAt)).ToListAsync(ct);
        var unread = await db.Notifications.CountAsync(n => n.UserId == userId && !n.IsRead, ct);
        return new NotificationList(items, unread);
    }

    public async Task MarkReadAsync(int userId, int? id, CancellationToken ct) =>
        await db.Notifications.Where(n => n.UserId == userId && !n.IsRead && (id == null || n.Id == id))
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true), ct);
}
