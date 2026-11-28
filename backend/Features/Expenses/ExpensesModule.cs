using ShopManagement.Api.Features.Expenses.Services;

namespace ShopManagement.Api.Features.Expenses;

public static class ExpensesModule
{
    public static IServiceCollection AddExpensesFeature(this IServiceCollection services)
    {
        services.AddScoped<ExpenseService>();
        services.AddScoped<CashSessionService>();
        return services;
    }
}
