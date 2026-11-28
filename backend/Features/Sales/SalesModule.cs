using ShopManagement.Api.Features.Sales.Services;

namespace ShopManagement.Api.Features.Sales;

public static class SalesModule
{
    public static IServiceCollection AddSalesFeature(this IServiceCollection services)
    {
        services.AddScoped<SalesService>();
        services.AddScoped<ReceiptService>();
        return services;
    }
}
