using ShopManagement.Api.Features.Products.PriceLists;
using ShopManagement.Api.Features.Products.Services;

namespace ShopManagement.Api.Features.Products;

public static class ProductsModule
{
    public static IServiceCollection AddProductsFeature(this IServiceCollection services)
    {
        services.AddScoped<ProductService>();
        services.AddScoped<QrService>();
        services.AddScoped<PriceSheetService>();
        services.AddScoped<FilterCatalogService>();
        services.AddSingleton<PriceListQueue>();
        services.AddScoped<PriceListImportService>();
        services.AddScoped<ClaudePriceListReader>();
        services.AddScoped<SakuraPriceListReader>();
        services.AddHostedService<PriceListWorker>();
        return services;
    }
}
