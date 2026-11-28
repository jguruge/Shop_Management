using ShopManagement.Api.Features.Catalog.Services;

namespace ShopManagement.Api.Features.Catalog;

public static class CatalogModule
{
    public static IServiceCollection AddCatalogFeature(this IServiceCollection services)
    {
        services.AddScoped<CategoryService>();
        services.AddScoped<ProductTypeService>();
        services.AddScoped<ReferenceDataService>();
        services.AddScoped<ProductCatalogService>();
        services.AddScoped<CatalogFinderService>();
        return services;
    }
}
