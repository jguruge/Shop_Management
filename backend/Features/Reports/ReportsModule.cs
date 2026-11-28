using ShopManagement.Api.Features.Reports.Services;

namespace ShopManagement.Api.Features.Reports;

public static class ReportsModule
{
    public static IServiceCollection AddReportsFeature(this IServiceCollection services)
    {
        services.AddScoped<ReportService>();
        return services;
    }
}
