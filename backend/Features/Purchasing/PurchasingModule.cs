using ShopManagement.Api.Features.Purchasing.Ocr;
using ShopManagement.Api.Features.Purchasing.Services;

namespace ShopManagement.Api.Features.Purchasing;

public static class PurchasingModule
{
    public static IServiceCollection AddPurchasingFeature(this IServiceCollection services)
    {
        services.AddScoped<SupplierService>();
        services.AddScoped<PurchaseInvoiceService>();
        services.AddScoped<PurchaseRequestService>();
        services.AddScoped<InvoiceOcrService>();
        services.AddSingleton<IInvoiceOcrProvider, ClaudeInvoiceOcrProvider>();
        services.AddSingleton<OcrQueue>();
        services.AddHostedService<OcrWorker>();
        return services;
    }
}
