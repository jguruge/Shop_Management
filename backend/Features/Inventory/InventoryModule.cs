using ShopManagement.Api.Features.Inventory.Services;

namespace ShopManagement.Api.Features.Inventory;

public static class InventoryModule
{
    public static IServiceCollection AddInventoryFeature(this IServiceCollection services)
    {
        services.AddScoped<StockService>();
        services.AddScoped<InventoryService>();
        return services;
    }
}
