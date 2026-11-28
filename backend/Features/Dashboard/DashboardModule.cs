using ShopManagement.Api.Features.Dashboard.Services;

namespace ShopManagement.Api.Features.Dashboard;

public static class DashboardModule
{
    public static IServiceCollection AddDashboardFeature(this IServiceCollection services)
    {
        services.AddScoped<DashboardService>();
        return services;
    }
}
