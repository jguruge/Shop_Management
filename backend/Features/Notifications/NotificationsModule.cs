using ShopManagement.Api.Features.Notifications.Services;

namespace ShopManagement.Api.Features.Notifications;

public static class NotificationsModule
{
    public static IServiceCollection AddNotificationsFeature(this IServiceCollection services)
    {
        services.AddScoped<NotificationService>();
        services.AddScoped<WeeklyAlertService>();
        services.AddScoped<BulkReminderService>();
        services.AddHostedService<ScheduledJobs>();
        return services;
    }
}
