using ShopManagement.Api.Features.Shared.Auditing;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Messaging;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Storage;

namespace ShopManagement.Api.Features.Shared;

public static class SharedModule
{
    public static IServiceCollection AddSharedServices(this IServiceCollection services, IConfiguration configuration)
    {
        services.AddHttpContextAccessor();
        services.AddMemoryCache();
        services.AddScoped<ICurrentUser, HttpCurrentUser>();
        services.AddScoped<AuditSaveChangesInterceptor>();
        services.AddScoped<NumberSequenceService>();
        services.AddScoped<SettingsService>();
        services.AddSingleton<IFileStorage, LocalFileStorage>();

        if (string.Equals(configuration["Sms:Provider"], "NotifyLk", StringComparison.OrdinalIgnoreCase))
            services.AddHttpClient<ISmsSender, NotifyLkSmsSender>();
        else
            services.AddSingleton<ISmsSender, LogOnlySmsSender>();

        return services;
    }
}
