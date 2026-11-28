using ShopManagement.Api.Features.Customers.Services;
using ShopManagement.Api.Features.Receivables.Services;

namespace ShopManagement.Api.Features.Customers;

public static class CustomersModule
{
    public static IServiceCollection AddCustomersFeature(this IServiceCollection services)
    {
        services.AddScoped<CustomerService>();
        services.AddScoped<ReceivablesService>();
        return services;
    }
}
