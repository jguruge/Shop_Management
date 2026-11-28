namespace ShopManagement.Api.Features.Dashboard.DTOs;

public record Kpi(string Key, string Label, decimal Value, decimal? Previous, string Format);

public record Point(string Label, decimal Value);
public record SeriesPoint(string Date, string Group, decimal Value);
public record NamedValue(string Name, decimal Value, decimal? Secondary = null, decimal? Tertiary = null);

public record TopProduct(int ProductId, string Name, decimal Quantity, decimal Revenue, decimal? Profit);
public record SlowItem(int ProductId, string Name, decimal Stock, decimal Value, DateTime? LastSold);
public record SellerRow(int UserId, string Name, int Bills, decimal Sales, decimal AverageBill, decimal Discounts, int BelowMinApprovals, decimal CreditGiven);

public record BusinessDashboard(
    IReadOnlyList<Kpi> Kpis,
    IReadOnlyList<SeriesPoint> SalesTrend,
    IReadOnlyList<SeriesPoint> PaymentMix,
    IReadOnlyList<NamedValue> CashVsCredit,
    IReadOnlyList<NamedValue> SalesByCategory,
    IReadOnlyList<TopProduct> TopProducts,
    IReadOnlyList<SlowItem> SlowStock,
    IReadOnlyList<NamedValue> LubricantLitres,
    IReadOnlyList<NamedValue> ProfitByBrand,
    IReadOnlyList<NamedValue> StockValueByCategory,
    IReadOnlyList<NamedValue> PurchasesBySupplier,
    IReadOnlyList<NamedValue> PayablesAging,
    IReadOnlyList<SeriesPoint> CashFlow,
    IReadOnlyList<NamedValue> ExpensesByType,
    IReadOnlyList<SellerRow> Sellers,
    IReadOnlyList<SeriesPoint> Discounts);

public record DebtorRow(int CustomerId, string Name, string Mobile, decimal Outstanding, decimal Overdue, int DaysOverdue, DateTime? LastPayment);
public record CustomerRow(int CustomerId, string Name, decimal Revenue, decimal? Profit, int Visits);
public record UtilisationRow(int CustomerId, string Name, decimal Outstanding, decimal CreditLimit, decimal Percent);
public record PromiseRow(int CustomerId, string Name, string Mobile, DateOnly PromiseDate, decimal Outstanding, string? Note);

public record CustomerDashboard(
    IReadOnlyList<Kpi> Kpis,
    IReadOnlyList<NamedValue> Aging,
    IReadOnlyList<DebtorRow> TopDebtors,
    IReadOnlyList<SeriesPoint> CollectionsTrend,
    IReadOnlyList<SeriesPoint> WeeklyAlertHistory,
    IReadOnlyList<CustomerRow> TopCustomers,
    IReadOnlyList<NamedValue> CustomerMix,
    IReadOnlyList<SeriesPoint> NewVsReturning,
    IReadOnlyList<NamedValue> AverageDaysToPay,
    IReadOnlyList<UtilisationRow> CreditUtilisation,
    IReadOnlyList<NamedValue> VehiclesServed,
    IReadOnlyList<PromiseRow> PromisesDue);

public record SellerDashboard(
    IReadOnlyList<Kpi> Kpis,
    IReadOnlyList<SeriesPoint> MySalesTrend,
    IReadOnlyList<DebtorRow> MyOverdueCustomers,
    IReadOnlyList<NamedValue> LowStock);

// Profit = net sale price (after discounts and returns) − cost price recorded on the line when it was sold
public record ProfitPeriod(string Start, int Bills, decimal Revenue, decimal Cost, decimal Profit, decimal? MarginPercent);
public record ProductProfit(int ProductId, string Name, string Sku, string Category, string? Unit, decimal Quantity,
    decimal Revenue, decimal Cost, decimal Profit, decimal? MarginPercent);

public record ProfitDashboard(
    string Period,
    IReadOnlyList<Kpi> Kpis,
    IReadOnlyList<Kpi> Quick,
    IReadOnlyList<ProfitPeriod> Periods,
    IReadOnlyList<ProductProfit> Products,
    IReadOnlyList<NamedValue> ByCategory,
    string? ProductName,
    string? CategoryName);
