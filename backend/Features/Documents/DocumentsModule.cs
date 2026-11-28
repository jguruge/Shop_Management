using ShopManagement.Api.Features.Documents.Services;

namespace ShopManagement.Api.Features.Documents;

public static class DocumentsModule
{
    public static IServiceCollection AddDocumentsFeature(this IServiceCollection services)
    {
        services.AddScoped<DocumentService>();
        return services;
    }
}
