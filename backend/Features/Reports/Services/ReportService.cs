using System.Globalization;
using System.Text;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Expenses.Services;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Notifications.Services;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Pdf;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Reports.Services;

public record ReportColumn(string Key, string Label, string Type = "text");

public record ReportResult(string Code, string Title, string? Subtitle, IReadOnlyList<ReportColumn> Columns,
    IReadOnlyList<IReadOnlyDictionary<string, object?>> Rows, IReadOnlyDictionary<string, object?>? Totals)
{
    public string Number { get; init; } = "";
    // What the report was narrowed down by, shown on screen and printed on the PDF
    public IReadOnlyList<AppliedFilter> Filters { get; init; } = [];
}

public record AppliedFilter(string Label, string Value);

// Filters: from, to, seller, customer, product, category, supplier, days, alert, saleStatus, method, expenseType, movementType, stockStatus
public record ReportInfo(string Code, string Number, string Group, string Title, string Description, bool ManagerOnly, IReadOnlyList<string> Filters);

public record ReportLookup(int Id, string Name);

public class ReportParams
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? CustomerId { get; set; }
    public int? SupplierId { get; set; }
    public int? SellerId { get; set; }
    public int? ProductId { get; set; }
    public int? AlertId { get; set; }
    public int Days { get; set; } = 90;
    public int? CategoryId { get; set; }
    public int? ExpenseTypeId { get; set; }
    public SaleStatus? SaleStatus { get; set; }
    public PaymentMethod? Method { get; set; }
    public StockMovementType? MovementType { get; set; }
    public string? StockStatus { get; set; }
    // Free text matched against every column
    public string? Search { get; set; }
}

// srs/14: every report can be viewed on screen or exported as PDF / CSV
public class ReportService(
    AppDbContext db,
    InventoryService inventory,
    ReceivablesService receivables,
    WeeklyAlertService alerts,
    CashSessionService cash,
    SettingsService settings,
    ICurrentUser currentUser)
{
    private static readonly CreditStatus[] Open = [CreditStatus.Unpaid, CreditStatus.PartiallyPaid];

    public static readonly IReadOnlyList<ReportInfo> Catalog =
    [
        new("daily-sales", "R-01", "Sales", "Daily sales summary", "Bills, discounts, returns and payments per day", false, ["from", "to", "seller"]),
        new("sales-detail", "R-02", "Sales", "Sales detail", "Every sale with customer, seller, paid and balance", true, ["from", "to", "customer", "seller", "saleStatus"]),
        new("sales-by-product", "R-03", "Sales", "Sales by product", "Quantity, revenue, cost and profit per product", true, ["from", "to", "category", "seller"]),
        new("sales-by-category", "R-04", "Sales", "Sales by category", "Revenue and profit per category", true, ["from", "to", "seller"]),
        new("sales-by-seller", "R-05", "Sales", "Sales by seller", "Bills, revenue, discounts and approvals per seller", true, ["from", "to"]),
        new("below-minimum", "R-21", "Sales", "Below-minimum sales", "Sales approved below the minimum price", true, ["from", "to", "seller"]),
        new("lubricant-sales", "R-24", "Sales", "Caltex lubricant sales", "Litres and value by product and month", true, ["from", "to", "product"]),
        new("stock-on-hand", "R-07", "Stock", "Stock on hand", "Quantity and value of every product", false, ["category", "supplier", "stockStatus"]),
        new("stock-movement", "R-08", "Stock", "Stock movements", "All stock in and out in a period", true, ["from", "to", "product", "category", "movementType"]),
        new("reorder", "R-09", "Stock", "Low stock / reorder", "Products at or below reorder level", true, []),
        new("dead-stock", "R-10", "Stock", "Dead / slow stock", "Products not sold for a number of days", true, ["days", "category"]),
        new("stock-valuation", "R-12", "Stock", "Stock valuation", "Stock value by category at cost and selling price", true, []),
        new("price-changes", "R-20", "Stock", "Price change history", "Old and new prices with who changed them", true, ["from", "to", "product"]),
        new("purchases-by-supplier", "R-13", "Purchasing", "Purchases by supplier", "Invoices, totals, paid and balance per supplier", true, ["from", "to", "supplier"]),
        new("payables-aging", "R-14", "Purchasing", "Supplier payables aging", "What the shop owes suppliers, by age", true, ["supplier"]),
        new("receivables-aging", "R-16", "Customers & credit", "Receivables aging", "Customer balances by days overdue", true, ["customer"]),
        new("weekly-unpaid", "R-17", "Customers & credit", "Weekly unpaid customers", "The end-of-week unpaid customer list", false, ["alert"]),
        new("collections", "R-18", "Customers & credit", "Collections", "Customer payments received", true, ["from", "to", "customer", "method"]),
        new("credit-vs-collected", "R-19", "Customers & credit", "Credit given vs collected", "Per week", true, ["from", "to"]),
        new("profit-loss", "R-06", "Finance", "Profit & loss", "Sales, cost of goods, gross profit, expenses, net profit", true, ["from", "to"]),
        new("expenses", "R-22", "Finance", "Expenses", "Expenses by date and type", true, ["from", "to", "expenseType", "method"]),
        new("cash-drawer", "R-23", "Finance", "Day-end / cash drawer", "Opening, expected, counted and difference per drawer", false, ["from", "to"]),
    ];

    public IReadOnlyList<ReportInfo> Available() =>
        Catalog.Where(r => currentUser.IsManagerOrAdmin || !r.ManagerOnly).ToList();

    public async Task<ReportResult> RunAsync(string code, ReportParams p, CancellationToken ct)
    {
        var info = Catalog.FirstOrDefault(r => r.Code == code) ?? throw new NotFoundException("Report", code);
        if (info.ManagerOnly && !currentUser.IsManagerOrAdmin) throw new ForbiddenException("This report is for managers.");
        if (!currentUser.IsManagerOrAdmin) p.SellerId = currentUser.Id; // Sellers only see their own figures

        var from = p.From ?? ShopClock.Today.AddDays(-29);
        var to = p.To ?? ShopClock.Today;
        var start = ShopClock.StartOfDayUtc(from);
        var end = ShopClock.StartOfDayUtc(to.AddDays(1));
        var period = $"{from:dd MMM yyyy} – {to:dd MMM yyyy}";

        var result = code switch
        {
            "daily-sales" => await DailySalesAsync(info, p, start, end, period, ct),
            "sales-detail" => await SalesDetailAsync(info, p, start, end, period, ct),
            "sales-by-product" => await SalesByAsync(info, p, start, end, period, "product", ct),
            "sales-by-category" => await SalesByAsync(info, p, start, end, period, "category", ct),
            "sales-by-seller" => await SalesBySellerAsync(info, start, end, period, ct),
            "profit-loss" => await ProfitLossAsync(info, from, to, start, end, period, ct),
            "stock-on-hand" => await StockOnHandAsync(info, p, ct),
            "stock-movement" => await StockMovementAsync(info, p, start, end, period, ct),
            "reorder" => await ReorderAsync(info, ct),
            "dead-stock" => await DeadStockAsync(info, p, ct),
            "stock-valuation" => await ValuationAsync(info, ct),
            "purchases-by-supplier" => await PurchasesAsync(info, p, from, to, period, ct),
            "payables-aging" => await PayablesAgingAsync(info, p, ct),
            "receivables-aging" => await ReceivablesAgingAsync(info, p, ct),
            "weekly-unpaid" => await WeeklyUnpaidAsync(info, p.AlertId, ct),
            "collections" => await CollectionsAsync(info, p, start, end, period, ct),
            "credit-vs-collected" => await CreditVsCollectedAsync(info, start, end, period, ct),
            "price-changes" => await PriceChangesAsync(info, p, start, end, period, ct),
            "below-minimum" => await BelowMinimumAsync(info, p, start, end, period, ct),
            "expenses" => await ExpensesAsync(info, p, from, to, period, ct),
            "cash-drawer" => await CashDrawerAsync(info, from, to, period, ct),
            "lubricant-sales" => await LubricantSalesAsync(info, p, start, end, period, ct),
            _ => throw new NotFoundException("Report", code)
        };
        return ApplySearch(result, p.Search) with { Number = info.Number, Filters = await DescribeFiltersAsync(info, p, ct) };
    }

    // Keep rows where any column contains the text; totals follow the rows that are left
    private static ReportResult ApplySearch(ReportResult r, string? search)
    {
        if (string.IsNullOrWhiteSpace(search)) return r;
        var words = search.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var rows = r.Rows.Where(row =>
        {
            var text = string.Join(" ", r.Columns.Select(c => Convert.ToString(row.GetValueOrDefault(c.Key), CultureInfo.InvariantCulture)));
            return words.All(w => text.Contains(w, StringComparison.OrdinalIgnoreCase));
        }).ToList();
        Dictionary<string, object?>? totals = null;
        if (r.Totals is not null && rows.Count > 0)
        {
            totals = new Dictionary<string, object?> { [r.Columns[0].Key] = "Total" };
            foreach (var c in r.Columns.Where(c => c.Type is "money" or "qty" or "number"))
                totals[c.Key] = rows.Sum(x => x.TryGetValue(c.Key, out var v) && v is not null ? Convert.ToDecimal(v, CultureInfo.InvariantCulture) : 0);
        }
        return r with { Rows = rows, Totals = totals };
    }

    private async Task<IReadOnlyList<AppliedFilter>> DescribeFiltersAsync(ReportInfo info, ReportParams p, CancellationToken ct)
    {
        var list = new List<AppliedFilter>();
        bool Has(string f) => info.Filters.Contains(f);
        if (Has("seller") && p.SellerId is not null)
            list.Add(new("Seller", await db.Users.Where(u => u.Id == p.SellerId).Select(u => u.FullName).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("customer") && p.CustomerId is not null)
            list.Add(new("Customer", await db.Customers.Where(c => c.Id == p.CustomerId).Select(c => c.Name).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("product") && p.ProductId is not null)
            list.Add(new("Product", await db.Products.Where(x => x.Id == p.ProductId).Select(x => x.Name).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("category") && p.CategoryId is not null)
            list.Add(new("Category", await db.Categories.Where(c => c.Id == p.CategoryId).Select(c => c.Name).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("supplier") && p.SupplierId is not null)
            list.Add(new("Supplier", await db.Suppliers.Where(x => x.Id == p.SupplierId).Select(x => x.Name).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("expenseType") && p.ExpenseTypeId is not null)
            list.Add(new("Expense type", await db.ExpenseTypes.Where(x => x.Id == p.ExpenseTypeId).Select(x => x.Name).FirstOrDefaultAsync(ct) ?? "—"));
        if (Has("saleStatus") && p.SaleStatus is not null) list.Add(new("Status", Words(p.SaleStatus.ToString()!)));
        if (Has("method") && p.Method is not null) list.Add(new("Paid by", Words(p.Method.ToString()!)));
        if (Has("movementType") && p.MovementType is not null) list.Add(new("Movement", Words(p.MovementType.ToString()!)));
        if (Has("stockStatus") && !string.IsNullOrEmpty(p.StockStatus)) list.Add(new("Stock", p.StockStatus switch { "Low" => "Low stock", "Out" => "Out of stock", _ => "In stock" }));
        if (!string.IsNullOrWhiteSpace(p.Search)) list.Add(new("Search", $"\"{p.Search.Trim()}\""));
        return list;
    }

    private static string Words(string pascal) => string.Concat(pascal.Select((ch, i) => i > 0 && char.IsUpper(ch) ? " " + char.ToLower(ch) : ch.ToString()));

    // Options for the seller filter
    public async Task<IReadOnlyList<ReportLookup>> SellersAsync(CancellationToken ct) =>
        await db.Users.AsNoTracking().OrderBy(u => u.FullName).Select(u => new ReportLookup(u.Id, u.FullName)).ToListAsync(ct);

    private static ReportResult Result(ReportInfo info, string? subtitle, ReportColumn[] columns,
        IEnumerable<Dictionary<string, object?>> rows, bool totals = true)
    {
        var list = rows.Select(r => (IReadOnlyDictionary<string, object?>)r).ToList();
        Dictionary<string, object?>? sum = null;
        if (totals && list.Count > 0)
        {
            sum = new Dictionary<string, object?> { [columns[0].Key] = "Total" };
            foreach (var c in columns.Where(c => c.Type is "money" or "qty" or "number"))
                sum[c.Key] = list.Sum(r => r.TryGetValue(c.Key, out var v) && v is not null ? Convert.ToDecimal(v, CultureInfo.InvariantCulture) : 0);
        }
        return new ReportResult(info.Code, info.Title, subtitle, columns, list, sum);
    }

    private async Task<ReportResult> DailySalesAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var sales = await db.Sales.AsNoTracking().Where(s => s.SaleDate >= start && s.SaleDate < end && s.Status != SaleStatus.Voided &&
                                                            (p.SellerId == null || s.SellerId == p.SellerId))
            .Select(s => new { s.SaleDate, s.Subtotal, s.Discount, s.Total, s.ReturnedAmount, Credit = s.Credit != null ? s.Credit.CreditAmount : 0,
                Payments = s.Payments.Select(x => new { x.Method, x.Amount }).ToList() })
            .ToListAsync(ct);
        var rows = sales.GroupBy(s => ShopClock.LocalDate(s.SaleDate)).OrderBy(g => g.Key).Select(g =>
        {
            decimal Paid(PaymentMethod m) => g.SelectMany(s => s.Payments).Where(x => x.Method == m).Sum(x => x.Amount);
            return new Dictionary<string, object?>
            {
                ["date"] = g.Key.ToString("yyyy-MM-dd"), ["bills"] = g.Count(), ["gross"] = g.Sum(s => s.Subtotal), ["discount"] = g.Sum(s => s.Discount),
                ["returns"] = g.Sum(s => s.ReturnedAmount), ["net"] = g.Sum(s => s.Total - s.ReturnedAmount),
                ["cash"] = Paid(PaymentMethod.Cash), ["card"] = Paid(PaymentMethod.Card), ["transfer"] = Paid(PaymentMethod.BankTransfer),
                ["cheque"] = Paid(PaymentMethod.Cheque), ["credit"] = g.Sum(s => s.Credit)
            };
        });
        return Result(info, period, [new("date", "Date", "date"), new("bills", "Bills", "number"), new("gross", "Gross", "money"),
            new("discount", "Bill discount", "money"), new("returns", "Returns", "money"), new("net", "Net sales", "money"),
            new("cash", "Cash", "money"), new("card", "Card", "money"), new("transfer", "Transfer", "money"), new("cheque", "Cheque", "money"),
            new("credit", "Credit", "money")], rows);
    }

    private async Task<ReportResult> SalesDetailAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var rows = await db.Sales.AsNoTracking()
            .Where(s => s.SaleDate >= start && s.SaleDate < end && (p.CustomerId == null || s.CustomerId == p.CustomerId) && (p.SellerId == null || s.SellerId == p.SellerId)
                        && (p.SaleStatus == null || s.Status == p.SaleStatus))
            .OrderBy(s => s.SaleDate)
            .Select(s => new { s.SaleNo, s.SaleDate, Customer = s.Customer != null ? s.Customer.Name : "Walk-in", Seller = s.Seller.FullName,
                Items = s.Items.Count, s.Total, s.PaidAmount, s.BalanceAmount, s.ReturnedAmount, s.Status })
            .ToListAsync(ct);
        return Result(info, period, [new("saleNo", "Sale"), new("date", "Date", "datetime"), new("customer", "Customer"), new("seller", "Seller"),
            new("items", "Items", "number"), new("total", "Total", "money"), new("paid", "Paid", "money"), new("balance", "Balance", "money"),
            new("returned", "Returned", "money"), new("status", "Status")],
            rows.Select(s => new Dictionary<string, object?>
            {
                ["saleNo"] = s.SaleNo, ["date"] = ShopClock.ToLocal(s.SaleDate).ToString("yyyy-MM-dd HH:mm"), ["customer"] = s.Customer, ["seller"] = s.Seller,
                ["items"] = s.Items, ["total"] = s.Status == SaleStatus.Voided ? 0 : s.Total, ["paid"] = s.Status == SaleStatus.Voided ? 0 : s.PaidAmount,
                ["balance"] = s.BalanceAmount, ["returned"] = s.ReturnedAmount, ["status"] = s.Status.ToString()
            }));
    }

    private record Line(int ProductId, string Product, int? CategoryId, string? Category, int SellerId, decimal Qty, decimal Revenue, decimal Cost, string? Unit);

    private async Task<List<Line>> LinesAsync(DateTime start, DateTime end, CancellationToken ct)
    {
        var raw = await db.SaleItems.AsNoTracking().Where(i => i.Sale.SaleDate >= start && i.Sale.SaleDate < end && i.Sale.Status != SaleStatus.Voided)
            .Select(i => new { ProductId = i.ProductId ?? 0, Name = i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item", CategoryId = i.Product != null ? i.Product.CategoryId : null, Category = i.Product != null && i.Product.Category != null ? i.Product.Category.Name : null, i.Sale.SellerId,
                Quantity = i.Quantity * i.UnitFactor, ReturnedQuantity = i.ReturnedQuantity * i.UnitFactor, i.LineTotal, UnitCost = i.UnitCost / i.UnitFactor,
                i.Sale.Subtotal, i.Sale.Discount, Unit = i.Product != null && i.Product.Unit != null ? i.Product.Unit.Symbol : i.UnitLabel })
            .ToListAsync(ct);
        return raw.Select(i =>
        {
            var share = i.Subtotal == 0 ? 0 : i.Discount * i.LineTotal / i.Subtotal;
            var kept = i.Quantity - i.ReturnedQuantity;
            var revenue = i.Quantity == 0 ? 0 : (i.LineTotal - share) * kept / i.Quantity;
            return new Line(i.ProductId, i.Name, i.CategoryId, i.Category, i.SellerId, kept, Math.Round(revenue, 2), Math.Round(kept * i.UnitCost, 2), i.Unit);
        }).ToList();
    }

    private async Task<ReportResult> SalesByAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, string by, CancellationToken ct)
    {
        var lines = (await LinesAsync(start, end, ct))
            .Where(l => (p.CategoryId == null || l.CategoryId == p.CategoryId) && (p.SellerId == null || l.SellerId == p.SellerId)).ToList();
        var rows = lines.GroupBy(l => by == "product" ? l.Product : l.Category ?? "Uncategorised")
            .Select(g => new Dictionary<string, object?>
            {
                ["name"] = g.Key, ["qty"] = g.Sum(l => l.Qty), ["revenue"] = g.Sum(l => l.Revenue), ["cost"] = g.Sum(l => l.Cost),
                ["profit"] = g.Sum(l => l.Revenue - l.Cost),
                ["margin"] = g.Sum(l => l.Revenue) == 0 ? 0 : Math.Round(g.Sum(l => l.Revenue - l.Cost) / g.Sum(l => l.Revenue) * 100, 1)
            }).OrderByDescending(r => (decimal)r["revenue"]!);
        return Result(info, period, [new("name", by == "product" ? "Product" : "Category"), new("qty", "Qty", "qty"), new("revenue", "Revenue", "money"),
            new("cost", "Cost", "money"), new("profit", "Profit", "money"), new("margin", "Margin %", "percent")], rows);
    }

    private async Task<ReportResult> SalesBySellerAsync(ReportInfo info, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var sales = await db.Sales.AsNoTracking().Where(s => s.SaleDate >= start && s.SaleDate < end && s.Status != SaleStatus.Voided)
            .Select(s => new { Seller = s.Seller.FullName, s.Total, s.ReturnedAmount, s.Discount, Credit = s.Credit != null ? s.Credit.CreditAmount : 0,
                BelowMin = s.Items.Count(i => i.BelowMinApprovedById != null) })
            .ToListAsync(ct);
        return Result(info, period, [new("seller", "Seller"), new("bills", "Bills", "number"), new("sales", "Net sales", "money"),
            new("average", "Average bill", "money"), new("discount", "Bill discounts", "money"), new("credit", "Credit given", "money"),
            new("belowMin", "Below-min approvals", "number")],
            sales.GroupBy(s => s.Seller).Select(g => new Dictionary<string, object?>
            {
                ["seller"] = g.Key, ["bills"] = g.Count(), ["sales"] = g.Sum(s => s.Total - s.ReturnedAmount),
                ["average"] = Math.Round(g.Average(s => s.Total - s.ReturnedAmount), 2), ["discount"] = g.Sum(s => s.Discount),
                ["credit"] = g.Sum(s => s.Credit), ["belowMin"] = g.Sum(s => s.BelowMin)
            }));
    }

    private async Task<ReportResult> ProfitLossAsync(ReportInfo info, DateOnly from, DateOnly to, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        if (!currentUser.IsAdmin) throw new ForbiddenException("Profit & loss is for the Admin.");
        var lines = await LinesAsync(start, end, ct);
        var expenses = await db.Expenses.AsNoTracking().Where(e => e.ExpenseDate >= from && e.ExpenseDate <= to)
            .GroupBy(e => e.ExpenseType.Name).Select(g => new { g.Key, Amount = g.Sum(e => e.Amount) }).ToListAsync(ct);
        var writeOffs = await db.CreditSales.AsNoTracking().Where(c => c.Status == CreditStatus.WrittenOff && c.UpdatedAt >= start && c.UpdatedAt < end)
            .SumAsync(c => c.WrittenOffAmount, ct);
        var revenue = lines.Sum(l => l.Revenue);
        var cogs = lines.Sum(l => l.Cost);
        var rows = new List<Dictionary<string, object?>>
        {
            new() { ["item"] = "Net sales", ["amount"] = revenue },
            new() { ["item"] = "Cost of goods sold", ["amount"] = -cogs },
            new() { ["item"] = "Gross profit", ["amount"] = revenue - cogs }
        };
        rows.AddRange(expenses.OrderByDescending(e => e.Amount).Select(e => new Dictionary<string, object?> { ["item"] = $"Expense — {e.Key}", ["amount"] = -e.Amount }));
        if (writeOffs > 0) rows.Add(new() { ["item"] = "Bad debt written off", ["amount"] = -writeOffs });
        rows.Add(new() { ["item"] = "Net profit", ["amount"] = revenue - cogs - expenses.Sum(e => e.Amount) - writeOffs });
        return Result(info, period, [new("item", "Item"), new("amount", "Amount (LKR)", "money")], rows, totals: false);
    }

    private async Task<ReportResult> StockOnHandAsync(ReportInfo info, ReportParams f, CancellationToken ct)
    {
        var canSeeCost = currentUser.CanSeeCost;
        var query = db.Products.AsNoTracking().Where(p => p.Status != ProductStatus.Inactive
                                                          && (f.CategoryId == null || p.CategoryId == f.CategoryId)
                                                          && (f.SupplierId == null || p.SupplierId == f.SupplierId));
        query = f.StockStatus switch
        {
            "Out" => query.Where(p => p.StockQuantity <= 0),
            "Low" => query.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel),
            "InStock" => query.Where(p => p.StockQuantity > p.ReorderLevel),
            _ => query
        };
        var rows = await query.OrderBy(p => p.Name)
            .Select(p => new { p.Sku, p.Name, Category = p.Category != null ? p.Category.Name : null, Unit = p.Unit != null ? p.Unit.Symbol : null,
                p.ShelfLocation, p.StockQuantity, p.CostPrice, p.SellingPrice })
            .ToListAsync(ct);
        var columns = new List<ReportColumn> { new("sku", "SKU"), new("name", "Product"), new("category", "Category"), new("location", "Location"),
            new("stock", "Stock", "qty"), new("unit", "Unit") };
        if (canSeeCost) columns.AddRange([new("cost", "Cost", "money"), new("value", "Value at cost", "money")]);
        columns.Add(new("sellingValue", "Value at selling", "money"));
        return Result(info, $"As at {ShopClock.LocalNow:dd MMM yyyy HH:mm}", columns.ToArray(), rows.Select(p => new Dictionary<string, object?>
        {
            ["sku"] = p.Sku, ["name"] = p.Name, ["category"] = p.Category, ["location"] = p.ShelfLocation, ["stock"] = p.StockQuantity, ["unit"] = p.Unit,
            ["cost"] = canSeeCost ? p.CostPrice : null, ["value"] = canSeeCost ? Math.Round(Math.Max(p.StockQuantity, 0) * p.CostPrice, 2) : null,
            ["sellingValue"] = Math.Round(Math.Max(p.StockQuantity, 0) * p.SellingPrice, 2)
        }));
    }

    private async Task<ReportResult> StockMovementAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var rows = await db.StockMovements.AsNoTracking()
            .Where(m => m.OccurredAt >= start && m.OccurredAt < end && (p.ProductId == null || m.ProductId == p.ProductId)
                        && (p.CategoryId == null || m.Product.CategoryId == p.CategoryId) && (p.MovementType == null || m.Type == p.MovementType))
            .OrderBy(m => m.OccurredAt)
            .Select(m => new { m.OccurredAt, m.Product.Name, m.Type, m.Quantity, m.BalanceAfter, m.ReferenceNo, m.Reason, m.Note })
            .ToListAsync(ct);
        return Result(info, period, [new("date", "Date", "datetime"), new("product", "Product"), new("type", "Type"), new("in", "In", "qty"),
            new("out", "Out", "qty"), new("balance", "Balance"), new("reference", "Reference"), new("note", "Note")],
            rows.Select(m => new Dictionary<string, object?>
            {
                ["date"] = ShopClock.ToLocal(m.OccurredAt).ToString("yyyy-MM-dd HH:mm"), ["product"] = m.Name, ["type"] = m.Type.ToString(),
                ["in"] = m.Quantity > 0 ? m.Quantity : 0, ["out"] = m.Quantity < 0 ? -m.Quantity : 0, ["balance"] = m.BalanceAfter.ToString("0.###"),
                ["reference"] = m.ReferenceNo, ["note"] = string.Join(" ", new[] { m.Reason?.ToString(), m.Note }.Where(x => x != null))
            }));
    }

    private async Task<ReportResult> ReorderAsync(ReportInfo info, CancellationToken ct) =>
        Result(info, $"As at {ShopClock.Today:dd MMM yyyy}", [new("sku", "SKU"), new("name", "Product"), new("brand", "Brand"), new("stock", "Stock", "qty"),
            new("reorderLevel", "Reorder level", "qty"), new("suggested", "Suggested qty", "qty"), new("supplier", "Last supplier"),
            new("lastCost", "Last cost", "money")],
            (await inventory.ReorderSuggestionsAsync(ct)).Select(r => new Dictionary<string, object?>
            {
                ["sku"] = r.Sku, ["name"] = r.Name, ["brand"] = r.Brand, ["stock"] = r.Stock, ["reorderLevel"] = r.ReorderLevel,
                ["suggested"] = r.SuggestedQty, ["supplier"] = r.LastSupplier, ["lastCost"] = r.LastCost
            }), totals: false);

    private async Task<ReportResult> DeadStockAsync(ReportInfo info, ReportParams f, CancellationToken ct)
    {
        var days = f.Days;
        var cutoff = DateTime.UtcNow.AddDays(-Math.Max(days, 1));
        var lastSold = await db.SaleItems.AsNoTracking().Where(i => i.Sale.Status != SaleStatus.Voided && i.ProductId != null)
            .GroupBy(i => i.ProductId!.Value).Select(g => new { g.Key, Last = g.Max(i => i.Sale.SaleDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        var products = await db.Products.AsNoTracking().Where(p => p.StockQuantity > 0 && (f.CategoryId == null || p.CategoryId == f.CategoryId))
            .Select(p => new { p.Id, p.Sku, p.Name, p.StockQuantity, p.CostPrice, p.CreatedAt }).ToListAsync(ct);
        var rows = products.Where(p => (lastSold.TryGetValue(p.Id, out var l) ? l : p.CreatedAt) < cutoff)
            .Select(p => new Dictionary<string, object?>
            {
                ["sku"] = p.Sku, ["name"] = p.Name, ["stock"] = p.StockQuantity,
                ["lastSold"] = lastSold.TryGetValue(p.Id, out var l) ? ShopClock.LocalDate(l).ToString("yyyy-MM-dd") : "Never",
                ["value"] = Math.Round(p.StockQuantity * p.CostPrice, 2)
            }).OrderByDescending(r => (decimal)r["value"]!);
        return Result(info, $"Not sold in the last {days} days", [new("sku", "SKU"), new("name", "Product"), new("stock", "Stock", "qty"),
            new("lastSold", "Last sold"), new("value", "Value at cost", "money")], rows);
    }

    private async Task<ReportResult> ValuationAsync(ReportInfo info, CancellationToken ct) =>
        Result(info, $"As at {ShopClock.Today:dd MMM yyyy}", [new("group", "Category"), new("products", "Products", "number"),
            new("qty", "Quantity", "qty"), new("cost", "Value at cost", "money"), new("selling", "Value at selling", "money")],
            (await inventory.ValuationAsync("category", ct)).Select(v => new Dictionary<string, object?>
            {
                ["group"] = v.Group, ["products"] = v.Products, ["qty"] = v.Quantity, ["cost"] = v.CostValue, ["selling"] = v.SellingValue
            }));

    private async Task<ReportResult> PurchasesAsync(ReportInfo info, ReportParams p, DateOnly from, DateOnly to, string period, CancellationToken ct)
    {
        var rows = await db.PurchaseInvoices.AsNoTracking().Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.InvoiceDate >= from && i.InvoiceDate <= to
                                                                      && (p.SupplierId == null || i.SupplierId == p.SupplierId))
            .GroupBy(i => i.Supplier.Name)
            .Select(g => new { g.Key, Count = g.Count(), Total = g.Sum(i => i.GrandTotal),
                Paid = g.Sum(i => i.PaymentType == PurchasePaymentType.Cash ? i.GrandTotal : i.PaidAmount) })
            .ToListAsync(ct);
        return Result(info, period, [new("supplier", "Supplier"), new("invoices", "Invoices", "number"), new("total", "Purchased", "money"),
            new("paid", "Paid", "money"), new("balance", "Balance", "money")],
            rows.OrderByDescending(r => r.Total).Select(r => new Dictionary<string, object?>
            {
                ["supplier"] = r.Key, ["invoices"] = r.Count, ["total"] = r.Total, ["paid"] = r.Paid, ["balance"] = r.Total - r.Paid
            }));
    }

    private async Task<ReportResult> PayablesAgingAsync(ReportInfo info, ReportParams p, CancellationToken ct)
    {
        var today = ShopClock.Today;
        var rows = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Credit && i.PaidAmount < i.GrandTotal
                        && (p.SupplierId == null || i.SupplierId == p.SupplierId))
            .Select(i => new { Supplier = i.Supplier.Name, Balance = i.GrandTotal - i.PaidAmount, Due = i.DueDate ?? i.InvoiceDate }).ToListAsync(ct);
        return Result(info, $"As at {today:dd MMM yyyy}", [new("supplier", "Supplier"), new("current", "Not due", "money"), new("d30", "1–30 days", "money"),
            new("d60", "31–60 days", "money"), new("d60plus", "60+ days", "money"), new("total", "Total", "money")],
            rows.GroupBy(r => r.Supplier).Select(g =>
            {
                decimal B(int a, int b) => g.Where(r => { var d = today.DayNumber - r.Due.DayNumber; return d >= a && d <= b; }).Sum(r => r.Balance);
                return new Dictionary<string, object?>
                {
                    ["supplier"] = g.Key, ["current"] = B(int.MinValue, 0), ["d30"] = B(1, 30), ["d60"] = B(31, 60), ["d60plus"] = B(61, int.MaxValue),
                    ["total"] = g.Sum(r => r.Balance)
                };
            }));
    }

    private async Task<ReportResult> ReceivablesAgingAsync(ReportInfo info, ReportParams p, CancellationToken ct)
    {
        var aging = await receivables.AgingAsync(null, ct);
        var customerName = p.CustomerId is null ? null : await db.Customers.Where(c => c.Id == p.CustomerId).Select(c => c.Name).FirstOrDefaultAsync(ct);
        return Result(info, $"As at {ShopClock.Today:dd MMM yyyy}", [new("customer", "Customer"), new("mobile", "Mobile"), new("current", "Current", "money"),
            new("d7", "1–7", "money"), new("d30", "8–30", "money"), new("d60", "31–60", "money"), new("d90", "61–90", "money"),
            new("d90plus", "90+", "money"), new("total", "Total", "money")],
            aging.Rows.Where(r => customerName == null || r.Name == customerName).Select(r => new Dictionary<string, object?>
            {
                ["customer"] = r.Name, ["mobile"] = r.Mobile, ["current"] = r.Current, ["d7"] = r.Days1To7, ["d30"] = r.Days8To30,
                ["d60"] = r.Days31To60, ["d90"] = r.Days61To90, ["d90plus"] = r.Over90, ["total"] = r.Total
            }));
    }

    private async Task<ReportResult> WeeklyUnpaidAsync(ReportInfo info, int? alertId, CancellationToken ct)
    {
        var alert = alertId is null ? await alerts.LatestAsync(ct) : await alerts.GetAsync(alertId.Value, ct);
        if (alert is null) return Result(info, "No weekly alert has been generated yet", [new("customer", "Customer")], []);
        return Result(info, $"Week ending {alert.WeekEnding:ddd dd MMM yyyy}", [new("customer", "Customer"), new("mobile", "Phone"),
            new("outstanding", "Outstanding", "money"), new("overdue", "Overdue", "money"), new("oldest", "Oldest unpaid"), new("days", "Days", "number"),
            new("lastPayment", "Last payment"), new("now", "Owes now", "money")],
            alert.Lines.Select(l => new Dictionary<string, object?>
            {
                ["customer"] = l.CustomerName, ["mobile"] = l.Mobile, ["outstanding"] = l.Outstanding, ["overdue"] = l.Overdue,
                ["oldest"] = l.OldestUnpaidDate.ToString("yyyy-MM-dd"), ["days"] = l.DaysSinceOldest,
                ["lastPayment"] = l.LastPaymentDate is null ? "—" : ShopClock.LocalDate(l.LastPaymentDate.Value).ToString("yyyy-MM-dd"),
                ["now"] = l.CurrentOutstanding
            }));
    }

    private async Task<ReportResult> CollectionsAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var rows = await db.CustomerPayments.AsNoTracking()
            .Where(x => x.Status == RecordStatus.Active && x.PaymentDate >= start && x.PaymentDate < end && (p.CustomerId == null || x.CustomerId == p.CustomerId)
                        && (p.Method == null || x.Method == p.Method))
            .OrderBy(x => x.PaymentDate)
            .Select(x => new { x.ReceiptNo, x.PaymentDate, x.Customer.Name, x.Method, x.Reference, x.Amount,
                By = db.Users.Where(u => u.Id == x.CreatedById).Select(u => u.FullName).FirstOrDefault() })
            .ToListAsync(ct);
        return Result(info, period, [new("receipt", "Receipt"), new("date", "Date", "datetime"), new("customer", "Customer"), new("method", "Method"),
            new("reference", "Reference"), new("by", "Received by"), new("amount", "Amount", "money")],
            rows.Select(r => new Dictionary<string, object?>
            {
                ["receipt"] = r.ReceiptNo, ["date"] = ShopClock.ToLocal(r.PaymentDate).ToString("yyyy-MM-dd HH:mm"), ["customer"] = r.Name,
                ["method"] = r.Method.ToString(), ["reference"] = r.Reference, ["by"] = r.By, ["amount"] = r.Amount
            }));
    }

    private async Task<ReportResult> CreditVsCollectedAsync(ReportInfo info, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var credit = await db.CreditSales.AsNoTracking().Where(c => c.Sale.SaleDate >= start && c.Sale.SaleDate < end)
            .Select(c => new { c.Sale.SaleDate, c.CreditAmount }).ToListAsync(ct);
        var paid = await db.CustomerPayments.AsNoTracking().Where(p => p.Status == RecordStatus.Active && p.PaymentDate >= start && p.PaymentDate < end)
            .Select(p => new { p.PaymentDate, p.Amount }).ToListAsync(ct);
        string Week(DateTime utc) { var d = ShopClock.LocalDate(utc); return d.AddDays(-(((int)d.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd"); }
        var weeks = credit.Select(c => Week(c.SaleDate)).Concat(paid.Select(p => Week(p.PaymentDate))).Distinct().Order();
        return Result(info, period, [new("week", "Week starting"), new("credit", "Credit given", "money"), new("collected", "Collected", "money"),
            new("net", "Net change", "money")],
            weeks.Select(w =>
            {
                var c = credit.Where(x => Week(x.SaleDate) == w).Sum(x => x.CreditAmount);
                var p = paid.Where(x => Week(x.PaymentDate) == w).Sum(x => x.Amount);
                return new Dictionary<string, object?> { ["week"] = w, ["credit"] = c, ["collected"] = p, ["net"] = c - p };
            }));
    }

    private async Task<ReportResult> PriceChangesAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var rows = await db.PriceHistory.AsNoTracking()
            .Where(h => h.CreatedAt >= start && h.CreatedAt < end && (p.ProductId == null || h.ProductId == p.ProductId))
            .OrderByDescending(h => h.CreatedAt)
            .Select(h => new { h.CreatedAt, h.Product.Name, h.Field, h.OldValue, h.NewValue, h.Reason,
                By = db.Users.Where(u => u.Id == h.CreatedById).Select(u => u.FullName).FirstOrDefault() })
            .ToListAsync(ct);
        return Result(info, period, [new("date", "Date", "datetime"), new("product", "Product"), new("field", "Price"), new("old", "Old", "money"),
            new("new", "New", "money"), new("reason", "Reason"), new("by", "Changed by")],
            rows.Select(r => new Dictionary<string, object?>
            {
                ["date"] = ShopClock.ToLocal(r.CreatedAt).ToString("yyyy-MM-dd HH:mm"), ["product"] = r.Name, ["field"] = r.Field,
                ["old"] = r.OldValue, ["new"] = r.NewValue, ["reason"] = r.Reason, ["by"] = r.By
            }), totals: false);
    }

    private async Task<ReportResult> BelowMinimumAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var rows = await db.SaleItems.AsNoTracking()
            .Where(i => i.ProductId != null && i.BelowMinApprovedById != null && i.Sale.SaleDate >= start && i.Sale.SaleDate < end && (p.SellerId == null || i.Sale.SellerId == p.SellerId))
            .OrderByDescending(i => i.Sale.SaleDate)
            .Select(i => new { i.Sale.SaleNo, i.Sale.SaleDate, i.Product!.Name, i.Product.MinSellingPrice, i.Product.SellingPrice, i.UnitPrice, i.Quantity,
                Seller = i.Sale.Seller.FullName, Approver = db.Users.Where(u => u.Id == i.BelowMinApprovedById).Select(u => u.FullName).FirstOrDefault() })
            .ToListAsync(ct);
        return Result(info, period, [new("sale", "Sale"), new("date", "Date", "datetime"), new("product", "Product"), new("min", "Minimum", "money"),
            new("sold", "Sold at", "money"), new("qty", "Qty", "qty"), new("seller", "Seller"), new("approver", "Approved by")],
            rows.Select(r => new Dictionary<string, object?>
            {
                ["sale"] = r.SaleNo, ["date"] = ShopClock.ToLocal(r.SaleDate).ToString("yyyy-MM-dd HH:mm"), ["product"] = r.Name,
                ["min"] = r.MinSellingPrice ?? r.SellingPrice, ["sold"] = r.UnitPrice, ["qty"] = r.Quantity, ["seller"] = r.Seller, ["approver"] = r.Approver
            }), totals: false);
    }

    private async Task<ReportResult> ExpensesAsync(ReportInfo info, ReportParams p, DateOnly from, DateOnly to, string period, CancellationToken ct)
    {
        var rows = await db.Expenses.AsNoTracking().Where(e => e.ExpenseDate >= from && e.ExpenseDate <= to
                                                               && (p.ExpenseTypeId == null || e.ExpenseTypeId == p.ExpenseTypeId) && (p.Method == null || e.Method == p.Method))
            .OrderBy(e => e.ExpenseDate)
            .Select(e => new { e.ExpenseDate, Type = e.ExpenseType.Name, e.PaidTo, e.Method, e.Note, e.Amount }).ToListAsync(ct);
        return Result(info, period, [new("date", "Date", "date"), new("type", "Type"), new("paidTo", "Paid to"), new("method", "Method"),
            new("note", "Note"), new("amount", "Amount", "money")],
            rows.Select(e => new Dictionary<string, object?>
            {
                ["date"] = e.ExpenseDate.ToString("yyyy-MM-dd"), ["type"] = e.Type, ["paidTo"] = e.PaidTo, ["method"] = e.Method.ToString(),
                ["note"] = e.Note, ["amount"] = e.Amount
            }));
    }

    private async Task<ReportResult> CashDrawerAsync(ReportInfo info, DateOnly from, DateOnly to, string period, CancellationToken ct) =>
        Result(info, period, [new("opened", "Opened", "datetime"), new("user", "User"), new("opening", "Opening", "money"),
            new("sales", "Cash sales", "money"), new("collections", "Collections", "money"), new("out", "Expenses & refunds", "money"),
            new("expected", "Expected", "money"), new("counted", "Counted", "money"), new("difference", "Difference", "money")],
            (await cash.ListAsync(from, to, ct)).Select(s => new Dictionary<string, object?>
            {
                ["opened"] = ShopClock.ToLocal(s.OpenedAt).ToString("yyyy-MM-dd HH:mm"), ["user"] = s.UserName, ["opening"] = s.OpeningCash,
                ["sales"] = s.CashSales, ["collections"] = s.CashCollections, ["out"] = s.CashExpenses + s.CashOut - s.CashIn,
                ["expected"] = s.ExpectedCash, ["counted"] = s.CountedCash, ["difference"] = s.Difference
            }));

    private async Task<ReportResult> LubricantSalesAsync(ReportInfo info, ReportParams p, DateTime start, DateTime end, string period, CancellationToken ct)
    {
        var categories = await db.Categories.AsNoTracking().Select(c => new { c.Id, c.Name, c.ParentId }).ToListAsync(ct);
        bool IsLubricant(int? id)
        {
            var c = categories.FirstOrDefault(x => x.Id == id);
            while (c?.ParentId is not null) c = categories.FirstOrDefault(x => x.Id == c.ParentId);
            return c?.Name.Contains("Lubric", StringComparison.OrdinalIgnoreCase) == true;
        }
        var packs = await db.ProductAttributeValues.AsNoTracking().Where(v => v.AttributeDefinition.Code == "pack_size")
            .Select(v => new { v.ProductId, v.Value }).ToListAsync(ct);
        var litresPerPack = packs.ToDictionary(p => p.ProductId,
            p => decimal.TryParse(new string(p.Value.TakeWhile(ch => char.IsDigit(ch) || ch == '.').ToArray()), NumberStyles.Number, CultureInfo.InvariantCulture, out var l) ? l : 0);
        var items = await db.SaleItems.AsNoTracking()
            .Where(i => i.ProductId != null && i.Sale.SaleDate >= start && i.Sale.SaleDate < end && i.Sale.Status != SaleStatus.Voided && (p.ProductId == null || i.ProductId == p.ProductId))
            .Select(i => new { ProductId = i.ProductId!.Value, i.Product!.Name, i.Product.CategoryId, Unit = i.Product.Unit != null ? i.Product.Unit.Symbol : null,
                i.Sale.SaleDate, Qty = (i.Quantity - i.ReturnedQuantity) * i.UnitFactor, i.LineTotal, Quantity = i.Quantity * i.UnitFactor })
            .ToListAsync(ct);
        var rows = items.Where(i => IsLubricant(i.CategoryId))
            .GroupBy(i => new { Month = ShopClock.LocalDate(i.SaleDate).ToString("yyyy-MM"), i.Name, i.ProductId, i.Unit })
            .Select(g => new Dictionary<string, object?>
            {
                ["month"] = g.Key.Month, ["product"] = g.Key.Name, ["qty"] = g.Sum(i => i.Qty), ["unit"] = g.Key.Unit,
                ["litres"] = g.Sum(i => i.Qty * (g.Key.Unit == "L" ? 1 : litresPerPack.GetValueOrDefault(g.Key.ProductId))),
                ["value"] = Math.Round(g.Sum(i => i.Quantity == 0 ? 0 : i.LineTotal * i.Qty / i.Quantity), 2)
            }).OrderBy(r => r["month"]).ThenByDescending(r => (decimal)r["litres"]!);
        return Result(info, period, [new("month", "Month"), new("product", "Product"), new("qty", "Qty sold", "qty"), new("unit", "Unit"),
            new("litres", "Litres", "qty"), new("value", "Value", "money")], rows);
    }

    // ---------- Output formats ----------

    public async Task<byte[]> ToPdfAsync(ReportResult r, CancellationToken ct)
    {
        var shop = (await settings.GetAsync(ct)).Shop;
        var preparedBy = currentUser.Id is int uid ? await db.Users.Where(u => u.Id == uid).Select(u => u.FullName).FirstOrDefaultAsync(ct) : null;
        var numeric = r.Columns.Select(c => c.Type is "money" or "qty" or "number" or "percent").ToList();
        var rows = r.Rows.Select(row => (IReadOnlyList<string>)r.Columns.Select(c => Format(row.GetValueOrDefault(c.Key), c.Type)).ToList()).ToList();
        var totalRow = r.Totals is null ? null : r.Columns.Select(c => Format(r.Totals.GetValueOrDefault(c.Key), c.Type)).ToList();

        // Headline boxes: record count plus the main money totals
        var summary = new List<(string, string)> { ("Records", rows.Count.ToString("N0")) };
        if (r.Totals is not null)
            summary.AddRange(r.Columns.Where(c => c.Type == "money" && r.Totals.GetValueOrDefault(c.Key) is decimal)
                .Select(c => (c.Label, $"LKR {Format(r.Totals[c.Key], "money")}")).Take(3));

        return PdfStyles.Report(shop, new PdfReport
        {
            Title = r.Title,
            Subtitle = r.Subtitle,
            Reference = string.IsNullOrEmpty(r.Number) ? null : r.Number,
            Columns = r.Columns.Select((c, i) => new PdfColumn(c.Label, numeric[i])).ToList(),
            Rows = rows,
            TotalRow = totalRow,
            Summary = summary,
            Filters = r.Filters.Select(f => (f.Label, f.Value)).ToList(),
            PreparedBy = preparedBy,
            Landscape = r.Columns.Count > 7
        });
    }

    public static byte[] ToCsv(ReportResult r)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(c.Label))));
        foreach (var row in r.Rows) sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(Raw(row.GetValueOrDefault(c.Key))))));
        if (r.Totals is not null) sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(Raw(r.Totals.GetValueOrDefault(c.Key))))));
        return Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    private static string Raw(object? v) => v switch { null => "", decimal d => d.ToString(CultureInfo.InvariantCulture), _ => v.ToString() ?? "" };

    private static string Format(object? v, string type) => v switch
    {
        null => "",
        decimal d when type == "money" => d.ToString("N2"),
        decimal d when type == "percent" => d.ToString("0.#") + "%",
        decimal d => d.ToString("0.###"),
        int i => i.ToString(),
        _ => v.ToString() ?? ""
    };

    private static string Csv(string s) => s.IndexOfAny([',', '"', '\n']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
}
