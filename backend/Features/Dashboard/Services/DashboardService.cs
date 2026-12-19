using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Dashboard.DTOs;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Dashboard.Services;

// srs/13: aggregates are computed in memory over the period's rows, which suits a single shop's volumes
public class DashboardService(AppDbContext db, InventoryService inventory, ReceivablesService receivables, ICurrentUser currentUser)
{
    private static readonly CreditStatus[] Open = [CreditStatus.Unpaid, CreditStatus.PartiallyPaid];

    private record SaleRow(int Id, DateTime Date, int SellerId, int? CustomerId, decimal Total, decimal Returned, decimal Discount,
        decimal CreditAmount, decimal PaidAtSale, bool Voided);

    private record ItemRow(int SaleId, DateTime Date, int ProductId, string Name, int? CategoryId, string? Brand, string? Unit,
        decimal Qty, decimal Returned, decimal LineTotal, decimal UnitCost, decimal SaleSubtotal, decimal SaleDiscount, bool BelowMin, string Sku = "");

    private async Task<List<SaleRow>> SalesAsync(DateTime start, DateTime end, int? sellerId, CancellationToken ct) =>
        await db.Sales.AsNoTracking().Where(s => s.SaleDate >= start && s.SaleDate < end && (sellerId == null || s.SellerId == sellerId))
            .Select(s => new SaleRow(s.Id, s.SaleDate, s.SellerId, s.CustomerId, s.Total, s.ReturnedAmount, s.Discount,
                s.Credit != null ? s.Credit.CreditAmount : 0, s.Payments.Sum(p => p.Amount), s.Status == SaleStatus.Voided))
            .ToListAsync(ct);

    private async Task<List<ItemRow>> ItemsAsync(DateTime start, DateTime end, CancellationToken ct) =>
        await db.SaleItems.AsNoTracking().Where(i => i.Sale.SaleDate >= start && i.Sale.SaleDate < end && i.Sale.Status != SaleStatus.Voided)
            .Select(i => new ItemRow(i.SaleId, i.Sale.SaleDate, i.ProductId ?? 0, i.Product != null ? i.Product.Name : i.ManualName ?? "Manual item", i.Product != null ? i.Product.CategoryId : null,
                i.Product != null && i.Product.Brand != null ? i.Product.Brand.Name : null, i.Product != null && i.Product.Unit != null ? i.Product.Unit.Symbol : i.UnitLabel,
                i.Quantity * i.UnitFactor, i.ReturnedQuantity * i.UnitFactor, i.LineTotal, i.UnitCost / i.UnitFactor, i.Sale.Subtotal, i.Sale.Discount, i.BelowMinApprovedById != null, i.Product != null ? i.Product.Sku : ""))
            .ToListAsync(ct);

    // Net revenue of a line after its share of the bill discount and returns
    private static decimal Revenue(ItemRow i) =>
        i.Qty == 0 ? 0 : (i.LineTotal - (i.SaleSubtotal == 0 ? 0 : i.SaleDiscount * i.LineTotal / i.SaleSubtotal)) * (i.Qty - i.Returned) / i.Qty;

    private static decimal Profit(ItemRow i) => Revenue(i) - (i.Qty - i.Returned) * i.UnitCost;

    private static string Bucket(DateTime utc, string granularity)
    {
        var d = ShopClock.LocalDate(utc);
        return granularity switch
        {
            "month" => $"{d:yyyy-MM}-01",
            "week" => d.AddDays(-(((int)d.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd"),
            _ => d.ToString("yyyy-MM-dd")
        };
    }

    private static string Granularity(DateOnly from, DateOnly to) =>
        (to.DayNumber - from.DayNumber) switch { > 120 => "month", > 45 => "week", _ => "day" };

    public async Task<BusinessDashboard> BusinessAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var start = ShopClock.StartOfDayUtc(from);
        var end = ShopClock.StartOfDayUtc(to.AddDays(1));
        var length = to.DayNumber - from.DayNumber + 1;
        var prevStart = ShopClock.StartOfDayUtc(from.AddDays(-length));
        var g = Granularity(from, to);
        var today = ShopClock.Today;

        var sales = await SalesAsync(prevStart, end, null, ct);
        var current = sales.Where(s => s.Date >= start && !s.Voided).ToList();
        var previous = sales.Where(s => s.Date < start && !s.Voided).ToList();
        var items = await ItemsAsync(prevStart, end, ct);
        var curItems = items.Where(i => i.Date >= start).ToList();
        var prevItems = items.Where(i => i.Date < start).ToList();

        var todayStart = ShopClock.StartOfDayUtc(today);
        var lastWeekDay = ShopClock.StartOfDayUtc(today.AddDays(-7));
        var salesToday = sales.Where(s => !s.Voided && s.Date >= todayStart).Sum(s => s.Total - s.Returned);
        var salesSameDayLastWeek = (await SalesAsync(lastWeekDay, lastWeekDay.AddDays(1), null, ct)).Where(s => !s.Voided).Sum(s => s.Total - s.Returned);

        var collections = await db.CustomerPayments.AsNoTracking().Where(p => p.Status == RecordStatus.Active && p.PaymentDate >= prevStart && p.PaymentDate < end)
            .Select(p => new { p.PaymentDate, p.Amount }).ToListAsync(ct);
        var expenses = await db.Expenses.AsNoTracking().Where(e => e.ExpenseDate >= from.AddDays(-length) && e.ExpenseDate <= to)
            .Select(e => new { e.ExpenseDate, e.Amount, Type = e.ExpenseType.Name }).ToListAsync(ct);
        var curExpenses = expenses.Where(e => e.ExpenseDate >= from).ToList();
        var prevExpenses = expenses.Where(e => e.ExpenseDate < from).ToList();

        var openCredits = await db.CreditSales.AsNoTracking().Where(c => Open.Contains(c.Status) && c.Balance > 0)
            .Select(c => new { c.Balance, c.DueDate }).ToListAsync(ct);
        var payables = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Credit && i.PaidAmount < i.GrandTotal)
            .Select(i => new { Balance = i.GrandTotal - i.PaidAmount, i.DueDate, i.InvoiceDate }).ToListAsync(ct);
        var stockRows = await db.Products.AsNoTracking().Where(p => p.Status != ProductStatus.Inactive)
            .Select(p => new { p.Id, p.Name, p.StockQuantity, p.CostPrice, p.ReorderLevel }).ToListAsync(ct);

        var grossProfit = curItems.Sum(Profit);
        var netSales = current.Sum(s => s.Total - s.Returned);
        var prevGross = prevItems.Sum(Profit);
        var kpis = new List<Kpi>
        {
            new("salesToday", "Sales today", salesToday, salesSameDayLastWeek, "money"),
            new("sales", "Net sales", netSales, previous.Sum(s => s.Total - s.Returned), "money"),
            new("collected", "Cash collected", current.Sum(s => s.PaidAtSale) + collections.Where(c => c.PaymentDate >= start).Sum(c => c.Amount),
                previous.Sum(s => s.PaidAtSale) + collections.Where(c => c.PaymentDate < start).Sum(c => c.Amount), "money"),
            new("grossProfit", "Gross profit", Math.Round(grossProfit, 2), Math.Round(prevGross, 2), "money"),
            new("margin", "Gross margin %", netSales == 0 ? 0 : Math.Round(grossProfit / netSales * 100, 1), null, "percent"),
            new("outstanding", "Outstanding receivables", openCredits.Sum(c => c.Balance), null, "money"),
            new("overdue", "Overdue receivables", openCredits.Where(c => c.DueDate < today).Sum(c => c.Balance), null, "money"),
            new("payablesDue", "Payables due in 7 days", payables.Where(p => p.DueDate <= today.AddDays(7)).Sum(p => p.Balance), null, "money"),
            new("stockValue", "Stock value (cost)", Math.Round(stockRows.Sum(p => Math.Max(p.StockQuantity, 0) * p.CostPrice), 2), null, "money"),
            new("lowStock", "Low-stock items", stockRows.Count(p => p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel), null, "number"),
            new("expenses", "Expenses", curExpenses.Sum(e => e.Amount), prevExpenses.Sum(e => e.Amount), "money"),
            new("netProfit", "Net profit", Math.Round(grossProfit - curExpenses.Sum(e => e.Amount), 2), Math.Round(prevGross - prevExpenses.Sum(e => e.Amount), 2), "money")
        };

        var trend = current.GroupBy(s => Bucket(s.Date, g)).OrderBy(x => x.Key)
            .SelectMany(x => new[]
            {
                new SeriesPoint(x.Key, "Sales", x.Sum(s => s.Total - s.Returned)),
                new SeriesPoint(x.Key, "Gross profit", Math.Round(curItems.Where(i => Bucket(i.Date, g) == x.Key).Sum(Profit), 2))
            }).ToList();

        var payments = await db.SalePayments.AsNoTracking()
            .Where(p => p.Sale.SaleDate >= start && p.Sale.SaleDate < end && p.Sale.Status != SaleStatus.Voided)
            .Select(p => new { p.Sale.SaleDate, p.Method, p.Amount }).ToListAsync(ct);
        var paymentMix = payments.GroupBy(p => (Bucket(p.SaleDate, g), p.Method.ToString()))
            .Select(x => new SeriesPoint(x.Key.Item1, x.Key.Item2, x.Sum(p => p.Amount)))
            .Concat(current.Where(s => s.CreditAmount > 0).GroupBy(s => Bucket(s.Date, g)).Select(x => new SeriesPoint(x.Key, "Credit", x.Sum(s => s.CreditAmount))))
            .OrderBy(p => p.Date).ToList();

        var categories = await db.Categories.AsNoTracking().Select(c => new { c.Id, c.Name, c.ParentId }).ToListAsync(ct);
        string RootName(int? id)
        {
            var c = categories.FirstOrDefault(x => x.Id == id);
            while (c?.ParentId is not null) c = categories.FirstOrDefault(x => x.Id == c.ParentId);
            return c?.Name ?? "Uncategorised";
        }
        string CategoryName(int? id) => categories.FirstOrDefault(x => x.Id == id)?.Name ?? "Uncategorised";

        var byCategory = curItems.GroupBy(i => $"{RootName(i.CategoryId)} › {CategoryName(i.CategoryId)}")
            .Select(x => new NamedValue(x.Key, Math.Round(x.Sum(Revenue), 2), Math.Round(x.Sum(Profit), 2)))
            .OrderByDescending(x => x.Value).ToList();

        var top = curItems.Where(i => i.ProductId != 0).GroupBy(i => new { i.ProductId, i.Name })
            .Select(x => new TopProduct(x.Key.ProductId, x.Key.Name, x.Sum(i => i.Qty - i.Returned), Math.Round(x.Sum(Revenue), 2), Math.Round(x.Sum(Profit), 2)))
            .OrderByDescending(x => x.Revenue).Take(10).ToList();

        var lastSold = await db.SaleItems.AsNoTracking().Where(i => i.Sale.Status != SaleStatus.Voided && i.ProductId != null)
            .GroupBy(i => i.ProductId!.Value).Select(x => new { x.Key, Last = x.Max(i => i.Sale.SaleDate) }).ToDictionaryAsync(x => x.Key, x => x.Last, ct);
        var slowCutoff = DateTime.UtcNow.AddDays(-60);
        var slow = stockRows.Where(p => p.StockQuantity > 0 && (!lastSold.TryGetValue(p.Id, out var last) || last < slowCutoff))
            .Select(p => new SlowItem(p.Id, p.Name, p.StockQuantity, Math.Round(p.StockQuantity * p.CostPrice, 2), lastSold.TryGetValue(p.Id, out var l) ? l : null))
            .OrderByDescending(p => p.Value).Take(10).ToList();

        // Litres of lubricant sold: litre products directly, packs via their "Pack size" attribute
        var packSizes = await db.ProductAttributeValues.AsNoTracking()
            .Where(v => v.AttributeDefinition.Code == "pack_size")
            .Select(v => new { v.ProductId, v.Value }).ToListAsync(ct);
        var packLitres = packSizes.ToDictionary(p => p.ProductId, p => decimal.TryParse(new string(p.Value.TakeWhile(c => char.IsDigit(c) || c == '.').ToArray()), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var l) ? l : 0);
        var lubricants = curItems.Where(i => RootName(i.CategoryId).Contains("Lubric", StringComparison.OrdinalIgnoreCase))
            .GroupBy(i => CategoryName(i.CategoryId))
            .Select(x => new NamedValue(x.Key, x.Sum(i => (i.Qty - i.Returned) * (i.Unit == "L" ? 1 : packLitres.GetValueOrDefault(i.ProductId))), Math.Round(x.Sum(Revenue), 2)))
            .OrderByDescending(x => x.Value).ToList();

        var profitByBrand = curItems.GroupBy(i => i.Brand ?? "No brand")
            .Select(x => new NamedValue(x.Key, Math.Round(x.Sum(Profit), 2), Math.Round(x.Sum(Revenue), 2))).OrderByDescending(x => x.Value).Take(12).ToList();

        var valuation = await inventory.ValuationAsync("category", ct);

        var purchases = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.InvoiceDate >= from && i.InvoiceDate <= to)
            .GroupBy(i => i.Supplier.Name).Select(x => new NamedValue(x.Key, x.Sum(i => i.GrandTotal), null, null))
            .ToListAsync(ct);

        decimal PayBucket(int fromDays, int toDays) => payables.Where(p =>
        {
            var days = today.DayNumber - (p.DueDate ?? p.InvoiceDate).DayNumber;
            return days >= fromDays && days <= toDays;
        }).Sum(p => p.Balance);
        var payablesAging = new List<NamedValue>
        {
            new("Not due", PayBucket(int.MinValue, 0)), new("1–30 days", PayBucket(1, 30)),
            new("31–60 days", PayBucket(31, 60)), new("60+ days", PayBucket(61, int.MaxValue))
        };

        var supplierPayments = await db.SupplierPayments.AsNoTracking().Where(p => p.PaymentDate >= from && p.PaymentDate <= to)
            .Select(p => new { p.PaymentDate, p.Amount }).ToListAsync(ct);
        var cashPurchases = await db.PurchaseInvoices.AsNoTracking()
            .Where(i => i.Status == PurchaseInvoiceStatus.Posted && i.PaymentType == PurchasePaymentType.Cash && i.InvoiceDate >= from && i.InvoiceDate <= to)
            .Select(i => new { i.InvoiceDate, i.GrandTotal }).ToListAsync(ct);
        string WeekOf(DateOnly d) => d.AddDays(-(((int)d.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd");
        var moneyIn = payments.Select(p => (WeekOf(ShopClock.LocalDate(p.SaleDate)), p.Amount))
            .Concat(collections.Where(c => c.PaymentDate >= start).Select(c => (WeekOf(ShopClock.LocalDate(c.PaymentDate)), c.Amount)));
        var moneyOut = supplierPayments.Select(p => (WeekOf(p.PaymentDate), p.Amount))
            .Concat(cashPurchases.Select(p => (WeekOf(p.InvoiceDate), p.GrandTotal)))
            .Concat(curExpenses.Select(e => (WeekOf(e.ExpenseDate), e.Amount)));
        var cashFlow = moneyIn.GroupBy(x => x.Item1).Select(x => new SeriesPoint(x.Key, "Money in", x.Sum(v => v.Amount)))
            .Concat(moneyOut.GroupBy(x => x.Item1).Select(x => new SeriesPoint(x.Key, "Money out", x.Sum(v => v.Item2))))
            .OrderBy(p => p.Date).ToList();

        var users = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var sellers = current.GroupBy(s => s.SellerId).Select(x =>
        {
            var ids = x.Select(s => s.Id).ToHashSet();
            var lines = curItems.Where(i => ids.Contains(i.SaleId)).ToList();
            var sum = x.Sum(s => s.Total - s.Returned);
            return new SellerRow(x.Key, users.GetValueOrDefault(x.Key, "?"), x.Count(), sum, x.Count() == 0 ? 0 : Math.Round(sum / x.Count(), 2),
                x.Sum(s => s.Discount), lines.Count(i => i.BelowMin), x.Sum(s => s.CreditAmount));
        }).OrderByDescending(s => s.Sales).ToList();

        var lineDiscounts = await db.SaleItems.AsNoTracking()
            .Where(i => i.Sale.SaleDate >= start && i.Sale.SaleDate < end && i.Sale.Status != SaleStatus.Voided)
            .Select(i => new { i.Sale.SaleDate, Discount = i.Discount + (i.Quantity * i.UnitPrice - i.LineTotal - i.Discount) }).ToListAsync(ct);
        var discounts = current.Select(s => (Bucket(s.Date, g), s.Discount)).Concat(lineDiscounts.Select(d => (Bucket(d.SaleDate, g), d.Discount)))
            .GroupBy(x => x.Item1).OrderBy(x => x.Key).Select(x => new SeriesPoint(x.Key, "Discounts", x.Sum(v => v.Item2))).ToList();

        return new BusinessDashboard(kpis, trend, paymentMix,
            [new("Paid at sale", current.Sum(s => s.PaidAtSale)), new("Credit", current.Sum(s => s.CreditAmount))],
            byCategory, top, slow, lubricants, profitByBrand,
            valuation.Select(v => new NamedValue(v.Group, v.CostValue, v.SellingValue)).ToList(),
            purchases.OrderByDescending(p => p.Value).ToList(), payablesAging, cashFlow,
            curExpenses.GroupBy(e => e.Type).Select(x => new NamedValue(x.Key, x.Sum(e => e.Amount))).OrderByDescending(x => x.Value).ToList(),
            sellers, discounts);
    }

    public async Task<ProfitDashboard> ProfitAsync(DateOnly from, DateOnly to, string? period, int? productId, int? categoryId, CancellationToken ct)
    {
        var g = period is "day" or "week" or "month" ? period : Granularity(from, to);
        var length = to.DayNumber - from.DayNumber + 1;
        var start = ShopClock.StartOfDayUtc(from);
        var end = ShopClock.StartOfDayUtc(to.AddDays(1));
        var prevStart = ShopClock.StartOfDayUtc(from.AddDays(-length));

        var categories = await db.Categories.AsNoTracking().Select(c => new { c.Id, c.Name, c.ParentId }).ToListAsync(ct);
        // A category includes its sub-categories
        HashSet<int>? inCategory = null;
        if (categoryId is not null)
        {
            inCategory = [categoryId.Value];
            var queue = new Queue<int>([categoryId.Value]);
            while (queue.TryDequeue(out var id))
                foreach (var child in categories.Where(c => c.ParentId == id))
                    if (inCategory.Add(child.Id)) queue.Enqueue(child.Id);
        }
        bool Match(ItemRow i) => (productId == null || i.ProductId == productId) && (inCategory == null || (i.CategoryId is int c && inCategory.Contains(c)));
        decimal Cost(ItemRow i) => (i.Qty - i.Returned) * i.UnitCost;
        decimal? Margin(decimal revenue, decimal profit) => revenue == 0 ? null : Math.Round(profit / revenue * 100, 1);

        var items = (await ItemsAsync(prevStart, end, ct)).Where(Match).ToList();
        var cur = items.Where(i => i.Date >= start).ToList();
        var prev = items.Where(i => i.Date < start).ToList();

        Kpi[] Totals(string prefix, List<ItemRow> now, List<ItemRow> before)
        {
            var (r, p, pr, pp) = (now.Sum(Revenue), now.Sum(Profit), before.Sum(Revenue), before.Sum(Profit));
            return
            [
                new("revenue", "Sales (net)", Math.Round(r, 2), Math.Round(pr, 2), "money"),
                new("cost", "Cost of goods sold", Math.Round(now.Sum(Cost), 2), Math.Round(before.Sum(Cost), 2), "money"),
                new("profit", prefix + "Gross profit", Math.Round(p, 2), Math.Round(pp, 2), "money"),
                new("margin", "Profit margin %", Margin(r, p) ?? 0, Margin(pr, pp), "percent"),
                new("bills", "Bills", now.Select(i => i.SaleId).Distinct().Count(), before.Select(i => i.SaleId).Distinct().Count(), "number"),
            ];
        }

        // Today / this week / this month, each against the same days of the period before
        var today = ShopClock.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var monthStart = new DateOnly(today.Year, today.Month, 1);
        var lastMonthStart = monthStart.AddMonths(-1);
        var lastMonthEnd = lastMonthStart.AddDays(Math.Min(today.Day, DateTime.DaysInMonth(lastMonthStart.Year, lastMonthStart.Month)));
        var recent = (await ItemsAsync(ShopClock.StartOfDayUtc(new[] { lastMonthStart, weekStart.AddDays(-7) }.Min()), ShopClock.StartOfDayUtc(today.AddDays(1)), ct))
            .Where(Match).Select(i => (Day: ShopClock.LocalDate(i.Date), Row: i)).ToList();
        decimal ProfitBetween(DateOnly a, DateOnly bExclusive) => Math.Round(recent.Where(x => x.Day >= a && x.Day < bExclusive).Sum(x => Profit(x.Row)), 2);
        var quick = new List<Kpi>
        {
            new("today", "Profit today", ProfitBetween(today, today.AddDays(1)), ProfitBetween(today.AddDays(-1), today), "money"),
            new("week", "Profit this week", ProfitBetween(weekStart, today.AddDays(1)), ProfitBetween(weekStart.AddDays(-7), today.AddDays(-6)), "money"),
            new("month", "Profit this month", ProfitBetween(monthStart, today.AddDays(1)), ProfitBetween(lastMonthStart, lastMonthEnd), "money"),
        };

        // Every period in the range, including ones with no sales
        var buckets = new SortedSet<string>(StringComparer.Ordinal);
        for (var d = from; d <= to; d = d.AddDays(1)) buckets.Add(Bucket(ShopClock.StartOfDayUtc(d), g));
        var byBucket = cur.GroupBy(i => Bucket(i.Date, g)).ToDictionary(x => x.Key, x => x.ToList());
        var periods = buckets.Select(b =>
        {
            var rows = byBucket.GetValueOrDefault(b) ?? [];
            var (r, p) = (rows.Sum(Revenue), rows.Sum(Profit));
            return new ProfitPeriod(b, rows.Select(i => i.SaleId).Distinct().Count(), Math.Round(r, 2), Math.Round(rows.Sum(Cost), 2), Math.Round(p, 2), Margin(r, p));
        }).ToList();

        string CategoryName(int? id) => categories.FirstOrDefault(x => x.Id == id)?.Name ?? "Uncategorised";
        var products = cur.Where(i => i.ProductId != 0).GroupBy(i => i.ProductId).Select(x =>
        {
            var f = x.First();
            var (r, p) = (x.Sum(Revenue), x.Sum(Profit));
            return new ProductProfit(x.Key, f.Name, f.Sku, CategoryName(f.CategoryId), f.Unit, x.Sum(i => i.Qty - i.Returned),
                Math.Round(r, 2), Math.Round(x.Sum(Cost), 2), Math.Round(p, 2), Margin(r, p));
        }).OrderByDescending(p => p.Profit).ToList();

        var byCategory = cur.GroupBy(i => CategoryName(i.CategoryId))
            .Select(x => new NamedValue(x.Key, Math.Round(x.Sum(Profit), 2), Math.Round(x.Sum(Revenue), 2)))
            .OrderByDescending(x => x.Value).ToList();

        var productName = productId is null ? null : await db.Products.Where(p => p.Id == productId).Select(p => p.Name).FirstOrDefaultAsync(ct);
        return new ProfitDashboard(g, Totals("", cur, prev), quick, periods, products, byCategory, productName,
            categoryId is null ? null : CategoryName(categoryId));
    }

    public async Task<CustomerDashboard> CustomersAsync(DateOnly from, DateOnly to, CancellationToken ct)
    {
        var start = ShopClock.StartOfDayUtc(from);
        var end = ShopClock.StartOfDayUtc(to.AddDays(1));
        var today = ShopClock.Today;
        var canSeeCost = currentUser.CanSeeCost;

        var aging = await receivables.AgingAsync(null, ct);
        var collection = await receivables.CollectionListAsync(false, null, ct);

        var credits = await db.CreditSales.AsNoTracking().Where(c => c.Sale.SaleDate >= start && c.Sale.SaleDate < end)
            .Select(c => new { c.Sale.SaleDate, c.CreditAmount }).ToListAsync(ct);
        var payments = await db.CustomerPayments.AsNoTracking().Where(p => p.Status == RecordStatus.Active && p.PaymentDate >= start && p.PaymentDate < end)
            .Select(p => new { p.PaymentDate, p.Amount }).ToListAsync(ct);
        string WeekOf(DateTime utc) { var d = ShopClock.LocalDate(utc); return d.AddDays(-(((int)d.DayOfWeek + 6) % 7)).ToString("yyyy-MM-dd"); }
        var collectionsTrend = payments.GroupBy(p => WeekOf(p.PaymentDate)).Select(x => new SeriesPoint(x.Key, "Collected", x.Sum(p => p.Amount)))
            .Concat(credits.GroupBy(c => WeekOf(c.SaleDate)).Select(x => new SeriesPoint(x.Key, "New credit", x.Sum(c => c.CreditAmount))))
            .OrderBy(p => p.Date).ToList();

        var alertHistory = await db.WeeklyUnpaidAlerts.AsNoTracking().OrderByDescending(a => a.WeekEnding).Take(26)
            .Select(a => new { a.WeekEnding, a.TotalOutstanding, a.TotalOverdue }).ToListAsync(ct);
        var alertSeries = alertHistory.OrderBy(a => a.WeekEnding)
            .SelectMany(a => new[] { new SeriesPoint(a.WeekEnding.ToString("yyyy-MM-dd"), "Outstanding", a.TotalOutstanding),
                                     new SeriesPoint(a.WeekEnding.ToString("yyyy-MM-dd"), "Overdue", a.TotalOverdue) }).ToList();

        var sales = await db.Sales.AsNoTracking().Where(s => s.SaleDate >= start && s.SaleDate < end && s.Status != SaleStatus.Voided && s.CustomerId != null)
            .Select(s => new { s.CustomerId, s.Customer!.Name, s.Customer.Type, s.SaleDate, Net = s.Total - s.ReturnedAmount, s.VehicleNo,
                Cost = s.Items.Sum(i => (i.Quantity - i.ReturnedQuantity) * i.UnitCost) })
            .ToListAsync(ct);
        var walkInTotal = await db.Sales.Where(s => s.SaleDate >= start && s.SaleDate < end && s.Status != SaleStatus.Voided && s.CustomerId == null)
            .SumAsync(s => s.Total - s.ReturnedAmount, ct);

        var topCustomers = sales.GroupBy(s => new { s.CustomerId, s.Name })
            .Select(x => new CustomerRow(x.Key.CustomerId!.Value, x.Key.Name, x.Sum(s => s.Net), canSeeCost ? Math.Round(x.Sum(s => s.Net - s.Cost), 2) : null, x.Count()))
            .OrderByDescending(c => c.Revenue).Take(10).ToList();
        var mix = sales.GroupBy(s => s.Type.ToString()).Select(x => new NamedValue(x.Key, x.Sum(s => s.Net)))
            .Append(new NamedValue("Walk-in (no customer)", walkInTotal)).Where(x => x.Value > 0).OrderByDescending(x => x.Value).ToList();

        var firstPurchase = await db.Sales.AsNoTracking().Where(s => s.CustomerId != null && s.Status != SaleStatus.Voided)
            .GroupBy(s => s.CustomerId!.Value).Select(x => new { x.Key, First = x.Min(s => s.SaleDate) }).ToDictionaryAsync(x => x.Key, x => x.First, ct);
        var newVsReturning = sales.GroupBy(s => $"{ShopClock.LocalDate(s.SaleDate):yyyy-MM}-01")
            .SelectMany(x =>
            {
                var customers = x.Select(s => s.CustomerId!.Value).Distinct().ToList();
                var monthStart = DateOnly.Parse(x.Key);
                var isNew = customers.Count(c => ShopClock.LocalDate(firstPurchase[c]) >= monthStart);
                return new[] { new SeriesPoint(x.Key, "New", isNew), new SeriesPoint(x.Key, "Returning", customers.Count - isNew) };
            }).OrderBy(p => p.Date).ToList();

        // Days from sale to the payment that cleared it
        var paid = await db.PaymentAllocations.AsNoTracking()
            .Where(a => a.CreditSale.Status == CreditStatus.Paid && a.CustomerPayment.Status == RecordStatus.Active)
            .Select(a => new { a.CreditSaleId, a.CreditSale.Sale.SaleDate, a.CustomerPayment.PaymentDate, a.CreditSale.Customer.Type })
            .ToListAsync(ct);
        var daysToPay = paid.GroupBy(a => new { a.CreditSaleId, a.Type, a.SaleDate })
            .Select(x => new { x.Key.Type, Days = (x.Max(a => a.PaymentDate) - x.Key.SaleDate).TotalDays })
            .GroupBy(x => x.Type.ToString()).Select(x => new NamedValue(x.Key, Math.Round((decimal)x.Average(v => v.Days), 1))).ToList();

        var utilisation = await db.Customers.AsNoTracking().Where(c => c.CreditAllowed && c.CreditLimit > 0)
            .Select(c => new { c.Id, c.Name, c.CreditLimit,
                Outstanding = db.CreditSales.Where(cs => cs.CustomerId == c.Id && Open.Contains(cs.Status)).Sum(cs => cs.Balance) })
            .ToListAsync(ct);
        var utilRows = utilisation.Where(u => u.Outstanding / u.CreditLimit >= 0.8m)
            .Select(u => new UtilisationRow(u.Id, u.Name, u.Outstanding, u.CreditLimit, Math.Round(u.Outstanding / u.CreditLimit * 100, 1)))
            .OrderByDescending(u => u.Percent).ToList();

        var vehicles = await db.CustomerVehicles.AsNoTracking().Select(v => new { v.VehicleNo, v.Make, v.Model }).ToListAsync(ct);
        var vehicleMake = vehicles.GroupBy(v => v.VehicleNo).ToDictionary(x => x.Key, x => x.First().Make ?? "Unknown");
        var vehiclesServed = sales.Where(s => s.VehicleNo != null).GroupBy(s => vehicleMake.GetValueOrDefault(s.VehicleNo!, "Unknown"))
            .Select(x => new NamedValue(x.Key, x.Count())).OrderByDescending(x => x.Value).Take(10).ToList();

        var weekEnd = today.AddDays(7);
        var promises = collection.Where(c => c.PromiseDate is not null && c.PromiseDate <= weekEnd)
            .Select(c => new PromiseRow(c.CustomerId, c.Name, c.Mobile, c.PromiseDate!.Value, c.Outstanding, c.LastNote)).OrderBy(p => p.PromiseDate).ToList();

        var kpis = new List<Kpi>
        {
            new("outstanding", "Outstanding", aging.Totals.Total, null, "money"),
            new("overdue", "Overdue", aging.Totals.Total - aging.Totals.Current, null, "money"),
            new("debtors", "Customers owing", aging.Rows.Count, null, "number"),
            new("collected", "Collected in period", payments.Sum(p => p.Amount), null, "money"),
            new("newCredit", "New credit in period", credits.Sum(c => c.CreditAmount), null, "money"),
            new("activeCustomers", "Active customers", sales.Select(s => s.CustomerId).Distinct().Count(), null, "number")
        };

        return new CustomerDashboard(kpis,
            [new("Current", aging.Totals.Current), new("1–7 days", aging.Totals.Days1To7), new("8–30 days", aging.Totals.Days8To30),
             new("31–60 days", aging.Totals.Days31To60), new("61–90 days", aging.Totals.Days61To90), new("90+ days", aging.Totals.Over90)],
            collection.OrderByDescending(c => c.Outstanding).Take(10)
                .Select(c => new DebtorRow(c.CustomerId, c.Name, c.Mobile, c.Outstanding, c.Overdue, c.DaysOverdue, c.LastPaymentDate)).ToList(),
            collectionsTrend, alertSeries, topCustomers, mix, newVsReturning, daysToPay, utilRows, vehiclesServed, promises);
    }

    public async Task<SellerDashboard> SellerAsync(CancellationToken ct)
    {
        var me = currentUser.RequireId();
        var today = ShopClock.Today;
        var weekStart = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var sales = await SalesAsync(ShopClock.StartOfDayUtc(today.AddDays(-29)), ShopClock.StartOfDayUtc(today.AddDays(1)), me, ct);
        var valid = sales.Where(s => !s.Voided).ToList();
        var todays = valid.Where(s => ShopClock.LocalDate(s.Date) == today).ToList();
        var week = valid.Where(s => ShopClock.LocalDate(s.Date) >= weekStart).ToList();

        var myCredits = await db.CreditSales.AsNoTracking().Where(c => c.Sale.SellerId == me)
            .Select(c => new { c.CreditAmount, c.PaidAmount, c.Balance, c.Status }).ToListAsync(ct);
        var overdue = await receivables.CollectionListAsync(true, me, ct);
        var low = await db.Products.AsNoTracking()
            .Where(p => p.Status == ProductStatus.Active && p.ReorderLevel > 0 && p.StockQuantity <= p.ReorderLevel)
            .OrderBy(p => p.StockQuantity).Take(10).Select(p => new NamedValue(p.Name, p.StockQuantity, p.ReorderLevel, null)).ToListAsync(ct);

        var kpis = new List<Kpi>
        {
            new("salesToday", "My sales today", todays.Sum(s => s.Total - s.Returned), null, "money"),
            new("billsToday", "Bills today", todays.Count, null, "number"),
            new("salesWeek", "My sales this week", week.Sum(s => s.Total - s.Returned), null, "money"),
            new("creditGiven", "Credit I gave (all time)", myCredits.Sum(c => c.CreditAmount), null, "money"),
            new("creditCollected", "Collected on my credit", myCredits.Sum(c => c.PaidAmount), null, "money"),
            new("myOutstanding", "My customers still owe", myCredits.Where(c => Open.Contains(c.Status)).Sum(c => c.Balance), null, "money")
        };
        var trend = valid.GroupBy(s => ShopClock.LocalDate(s.Date).ToString("yyyy-MM-dd")).OrderBy(x => x.Key)
            .Select(x => new SeriesPoint(x.Key, "My sales", x.Sum(s => s.Total - s.Returned))).ToList();
        return new SellerDashboard(kpis, trend,
            overdue.Take(15).Select(c => new DebtorRow(c.CustomerId, c.Name, c.Mobile, c.Outstanding, c.Overdue, c.DaysOverdue, c.LastPaymentDate)).ToList(),
            low);
    }
}
