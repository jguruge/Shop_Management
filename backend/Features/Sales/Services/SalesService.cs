using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Auth.Services;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Notifications.Services;
using ShopManagement.Api.Features.Receivables.Services;
using ShopManagement.Api.Features.Sales.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Sales.Services;

public class SalesService(
    AppDbContext db,
    StockService stock,
    ReceivablesService receivables,
    AuthService auth,
    NumberSequenceService numbers,
    SettingsService settings,
    NotificationService notifications,
    ICurrentUser currentUser)
{
    public async Task<SaleDetail> CreateAsync(CreateSaleRequest r, CancellationToken ct)
    {
        if (r.Items.Count == 0) throw new BusinessRuleException("Add at least one item.");
        var app = await settings.GetAsync(ct);
        var sellerId = currentUser.RequireId();

        Customer? customer = null;
        if (r.CustomerId is not null)
        {
            customer = await db.Customers.FirstOrDefaultAsync(c => c.Id == r.CustomerId, ct) ?? throw new BusinessRuleException("Customer not found.");
        }

        var productIds = r.Items.Where(i => i.ProductId.HasValue).Select(i => i.ProductId!.Value).Distinct().ToList();
        var products = await db.Products.AsNoTracking().Include(p => p.Unit).Include(p => p.SellUnits)
            .Where(p => productIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id, ct);
        var minPrices = new Dictionary<SaleItem, decimal>();

        // Approval is checked once and only if something needs it
        int? approverId = null;
        async Task<int> RequireApprovalAsync(string reason, string code)
        {
            if (currentUser.IsManagerOrAdmin) return currentUser.RequireId();
            if (approverId is not null) return approverId.Value;
            if (string.IsNullOrWhiteSpace(r.ApprovalPin)) throw new BusinessRuleException(reason + " Manager approval is required.", code);
            approverId = (await auth.VerifyApprovalPinAsync(r.ApprovalPin, ct)).ApproverId;
            return approverId.Value;
        }

        if (r.FreeOfCharge)
        {
            if (string.IsNullOrWhiteSpace(r.Notes)) throw new BusinessRuleException("Enter the reason for giving these goods free of charge.", "note_required");
            if (r.Payments.Any(p => p.Amount != 0)) throw new BusinessRuleException("A free-of-charge sale cannot have payments.");
            await RequireApprovalAsync("Giving goods free of charge.", "free_of_charge");
        }

        // Build lines and enforce the price range (FR-SL-02..04)
        var sale = new Sale
        {
            SaleNo = "", SellerId = sellerId, CustomerId = customer?.Id, VehicleNo = r.VehicleNo?.Trim().ToUpperInvariant(),
            Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim(), IsFreeOfCharge = r.FreeOfCharge,
            ApprovedById = r.FreeOfCharge ? approverId ?? currentUser.RequireId() : null
        };
        foreach (var input in r.Items)
        {
            if (input.ProductId is null)
            {
                var name = input.ManualName?.Trim();
                var unit = string.IsNullOrWhiteSpace(input.ManualUnit) ? "pcs" : input.ManualUnit.Trim();
                if (string.IsNullOrWhiteSpace(name) || name.Length > 200 || unit.Length > 30)
                    throw new BusinessRuleException("Enter a valid name and unit for the manual item.");
                if (input.Quantity <= 0 || input.UnitPrice is null or < 0 || input.Discount < 0 ||
                    (!r.FreeOfCharge && input.Discount > input.Quantity * input.UnitPrice.Value))
                    throw new BusinessRuleException($"{name}: enter a positive quantity and a valid unit price and discount.");
                if (input.SellUnitId is not null) throw new BusinessRuleException("Manual items cannot use inventory selling units.");
                var price = r.FreeOfCharge ? 0 : input.UnitPrice.Value;
                var discount = r.FreeOfCharge ? 0 : input.Discount;
                sale.Items.Add(new SaleItem
                {
                    ManualName = name, UnitLabel = unit, Quantity = input.Quantity, UnitPrice = price,
                    UnitCost = 0, Discount = discount, LineTotal = Math.Round(input.Quantity * price - discount, 2),
                    BelowMinApprovedById = r.FreeOfCharge ? sale.ApprovedById : null
                });
                continue;
            }
            var product = products.GetValueOrDefault(input.ProductId.Value) ?? throw new BusinessRuleException("A product in the bill was not found.");
            if (product.Status != ProductStatus.Active) throw new BusinessRuleException($"{product.Name} is {product.Status.ToString().ToLower()} and cannot be sold.");
            if (input.Quantity <= 0) throw new BusinessRuleException($"{product.Name}: quantity must be greater than zero.");
            if (input.Discount < 0) throw new BusinessRuleException("Discount cannot be negative.");

            // Main unit, or one of the product's extra selling units (e.g. 100 ml)
            ProductSellUnit? sellUnit = null;
            if (input.SellUnitId is not null)
            {
                sellUnit = product.SellUnits.FirstOrDefault(u => u.Id == input.SellUnitId)
                           ?? throw new BusinessRuleException($"{product.Name}: that selling unit no longer exists.");
                if (input.Quantity != Math.Floor(input.Quantity)) throw new BusinessRuleException($"{product.Name}: sell whole {sellUnit.Label} units.");
            }
            else if (product.Unit is { AllowsDecimal: false } && input.Quantity != Math.Floor(input.Quantity))
                throw new BusinessRuleException($"{product.Name} is sold in whole {product.Unit.Name.ToLower()}s.");

            var factor = sellUnit?.Factor ?? 1;
            var defaultPrice = sellUnit is not null ? sellUnit.SellingPrice
                : customer?.PriceLevel == PriceLevel.Garage && product.GaragePrice is > 0 ? product.GaragePrice.Value : product.SellingPrice;
            var unitPrice = r.FreeOfCharge ? 0 : input.UnitPrice ?? defaultPrice;
            var max = Math.Max(sellUnit?.SellingPrice ?? product.SellingPrice, defaultPrice);
            if (unitPrice > max && !currentUser.IsManagerOrAdmin)
                throw new BusinessRuleException($"{product.Name}: price LKR {unitPrice:N2} is above the selling price LKR {max:N2}.", "above_max_price");

            var item = new SaleItem
            {
                ProductId = product.Id,
                Product = null!,
                Quantity = input.Quantity,
                SellUnitId = sellUnit?.Id,
                UnitLabel = sellUnit?.Label,
                UnitFactor = factor,
                UnitPrice = unitPrice,
                UnitCost = Math.Round(product.CostPrice * factor, 4),
                Discount = r.FreeOfCharge ? 0 : input.Discount,
                LineTotal = r.FreeOfCharge ? 0 : Math.Round(input.Quantity * unitPrice - input.Discount, 2),
                BelowMinApprovedById = r.FreeOfCharge ? sale.ApprovedById : null
            };
            sale.Items.Add(item);
            minPrices[item] = sellUnit is not null ? sellUnit.MinSellingPrice ?? sellUnit.SellingPrice : product.MinSellingPrice ?? product.SellingPrice;
        }

        sale.Subtotal = sale.Items.Sum(i => i.LineTotal);
        var billDiscount = r.FreeOfCharge ? 0 : r.BillDiscount;
        if (billDiscount < 0 || billDiscount > sale.Subtotal) throw new BusinessRuleException("Bill discount is not valid.");
        sale.Discount = billDiscount;
        sale.Total = sale.Subtotal - sale.Discount;

        // Minimum price check after spreading the bill discount over lines by value
        foreach (var item in sale.Items.Where(i => !r.FreeOfCharge && i.ProductId.HasValue))
        {
            var product = products[item.ProductId!.Value];
            var share = sale.Subtotal == 0 ? 0 : sale.Discount * item.LineTotal / sale.Subtotal;
            var effective = (item.LineTotal - share) / item.Quantity;
            var min = minPrices[item];
            if (effective < min - 0.005m)
                item.BelowMinApprovedById = await RequireApprovalAsync(
                    $"{product.Name}: LKR {effective:N2} is below the minimum price LKR {min:N2}.", "below_min_price");
        }

        // Seller discount cap (settings)
        var grossValue = sale.Items.Sum(i => i.Quantity * i.UnitPrice);
        var totalDiscount = grossValue - sale.Total;
        if (grossValue > 0 && totalDiscount / grossValue * 100 > app.Sales.MaxSellerDiscountPercent)
            await RequireApprovalAsync($"Discount {totalDiscount / grossValue * 100:0.#}% is above the {app.Sales.MaxSellerDiscountPercent}% limit.", "discount_limit");

        // Payments (FR-SL-10/11)
        foreach (var p in r.Payments.Where(p => p.Amount != 0))
        {
            if (p.Amount < 0) throw new BusinessRuleException("Payment amounts cannot be negative.");
            if (p.Method == PaymentMethod.Cheque && string.IsNullOrWhiteSpace(p.ChequeNo)) throw new BusinessRuleException("Cheque number is required.");
            sale.Payments.Add(new SalePayment { Method = p.Method, Amount = p.Amount, Reference = p.Reference, ChequeNo = p.ChequeNo, ChequeDate = p.ChequeDate });
        }
        sale.PaidAmount = sale.Payments.Sum(p => p.Amount);
        if (sale.PaidAmount > sale.Total) throw new BusinessRuleException("Payments are more than the bill total. Enter the amount applied, not the cash tendered.");
        sale.BalanceAmount = sale.Total - sale.PaidAmount;

        string? creditOverride = null;
        if (sale.BalanceAmount > 0)
        {
            if (customer is null) throw new BusinessRuleException("Select a customer for a credit or part-paid sale.", "customer_required"); // FR-SL-06
            var check = await receivables.CheckCreditAsync(customer.Id, sale.BalanceAmount, ct);
            if (customer.Status == CustomerStatus.Blocked)
                throw new BusinessRuleException(check.BlockReason ?? "This customer is blocked.", "credit_not_allowed");
            if (check.Blocked)
            {
                await RequireApprovalAsync(check.BlockReason!, "credit_blocked");
                creditOverride = check.BlockReason;
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        sale.SaleNo = await numbers.NextAsync("Sale", app.Numbering.SalePrefix, ct: ct);
        db.Sales.Add(sale);
        await db.SaveChangesAsync(ct);

        foreach (var group in sale.Items.Where(i => i.ProductId.HasValue).GroupBy(i => i.ProductId!.Value))
            await stock.ApplyAsync(new StockChange(group.Key, StockMovementType.Sale, -group.Sum(i => i.Quantity * i.UnitFactor),
                products[group.Key].CostPrice, "Sale", sale.Id, sale.SaleNo), ct);

        if (sale.BalanceAmount > 0)
            await receivables.CreateCreditAsync(sale, customer!, sale.BalanceAmount, ct);

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        var belowMin = sale.Items.Where(i => i.BelowMinApprovedById != null).ToList();
        if (sale.IsFreeOfCharge)
            await notifications.NotifyRolesAsync([Role.Admin], NotificationTypes.BelowMinimum, $"Free of charge: {sale.SaleNo}",
                $"{sale.Items.Count} item(s), cost LKR {sale.Items.Sum(i => i.Quantity * i.UnitCost):N2}. Reason: {sale.Notes}", $"/sales/{sale.Id}", ct);
        else if (belowMin.Count > 0)
            await notifications.NotifyRolesAsync([Role.Admin], NotificationTypes.BelowMinimum, $"Below-minimum price on {sale.SaleNo}",
                string.Join(", ", belowMin.Select(i => $"{products[i.ProductId!.Value].Name} @ LKR {i.UnitPrice:N2}")), $"/sales/{sale.Id}", ct);
        if (creditOverride is not null)
            await notifications.NotifyRolesAsync([Role.Admin], NotificationTypes.CreditOverride, $"Credit override on {sale.SaleNo}",
                $"{customer!.Name}: {creditOverride}", $"/sales/{sale.Id}", ct);

        return await GetAsync(sale.Id, ct);
    }

    public async Task<SaleDetail> GetAsync(int id, CancellationToken ct)
    {
        var s = await db.Sales.AsNoTracking()
            .Include(x => x.Customer).Include(x => x.Seller).Include(x => x.Credit)
            .Include(x => x.Items).ThenInclude(i => i.Product).ThenInclude(p => p!.Unit)
            .Include(x => x.Payments)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException(nameof(Sale), id);

        var canSeeCost = currentUser.CanSeeCost;
        var approverIds = s.Items.Where(i => i.BelowMinApprovedById != null).Select(i => i.BelowMinApprovedById!.Value).Distinct().ToList();
        var approvers = await db.Users.Where(u => approverIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
        var outstanding = s.CustomerId is null ? (decimal?)null : await receivables.OutstandingAsync(s.CustomerId.Value, ct);
        var net = s.Total - s.ReturnedAmount;
        var cost = s.Items.Sum(i => (i.Quantity - i.ReturnedQuantity) * i.UnitCost);

        return new SaleDetail(s.Id, s.SaleNo, s.SaleDate, s.CustomerId, s.Customer?.Name, s.Customer?.Mobile, s.SellerId, s.Seller.FullName,
            s.VehicleNo, s.Subtotal, s.Discount, s.Total, s.PaidAmount, s.BalanceAmount, s.ReturnedAmount, s.Status, s.Notes, s.VoidReason,
            s.Credit?.DueDate, s.IsFreeOfCharge,
            s.ApprovedById is null ? null : await db.Users.Where(u => u.Id == s.ApprovedById).Select(u => u.FullName).FirstOrDefaultAsync(ct),
            outstanding, canSeeCost && s.Status != SaleStatus.Voided ? Math.Round(net - cost, 2) : null,
            s.Items.Select(i => new SaleItemDto(i.Id, i.ProductId, i.Product?.Name ?? i.ManualName ?? "Manual item", i.Product?.Sku ?? "", i.Product?.Unit?.Symbol, i.UnitLabel, i.Quantity,
                i.UnitPrice, i.Discount, i.LineTotal, i.ReturnedQuantity, canSeeCost ? i.UnitCost : null,
                i.BelowMinApprovedById is { } a ? approvers.GetValueOrDefault(a) : null)).ToList(),
            s.Payments.Select(p => new SalePaymentDto(p.Method, p.Amount, p.Reference, p.ChequeNo, p.ChequeDate)).ToList());
    }

    public async Task<PagedResult<SaleListItem>> ListAsync(SaleQuery query, CancellationToken ct)
    {
        var q = db.Sales.AsNoTracking();
        if (query.From is not null) q = q.Where(s => s.SaleDate >= ShopClock.StartOfDayUtc(query.From.Value));
        if (query.To is not null) q = q.Where(s => s.SaleDate < ShopClock.StartOfDayUtc(query.To.Value.AddDays(1)));
        if (query.CustomerId is not null) q = q.Where(s => s.CustomerId == query.CustomerId);
        if (query.SellerId is not null) q = q.Where(s => s.SellerId == query.SellerId);
        if (query.Status is not null) q = q.Where(s => s.Status == query.Status);
        if (query.Credit == true) q = q.Where(s => s.Credit != null);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var t = $"%{query.Search.Trim()}%";
            q = q.Where(s => EF.Functions.ILike(s.SaleNo, t) || (s.Customer != null && EF.Functions.ILike(s.Customer.Name, t)) ||
                             (s.VehicleNo != null && EF.Functions.ILike(s.VehicleNo, t)));
        }
        return await q.OrderByDescending(s => s.SaleDate)
            .Select(s => new SaleListItem(s.Id, s.SaleNo, s.SaleDate, s.Customer != null ? s.Customer.Name : null, s.CustomerId,
                s.Seller.FullName, s.Total, s.PaidAmount, s.BalanceAmount, s.ReturnedAmount, s.Status, s.Items.Count,
                s.IsFreeOfCharge ? "Free of charge"
                    : s.BalanceAmount > 0 && !s.Payments.Any() ? "Credit"
                    : string.Join(" + ", s.Payments.Select(p => p.Method.ToString())) + (s.Credit != null ? " + Credit" : ""),
                s.IsFreeOfCharge))
            .ToPagedAsync(query, ct);
    }

    // FR-SL-31: Manager/Admin, same day only
    public async Task<SaleDetail> VoidAsync(int id, string reason, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sale = await db.Sales.Include(s => s.Items).Include(s => s.Credit).FirstOrDefaultAsync(s => s.Id == id, ct)
                   ?? throw new NotFoundException(nameof(Sale), id);
        if (sale.Status != SaleStatus.Completed) throw new BusinessRuleException("Only completed sales without returns can be voided.");
        if (ShopClock.LocalDate(sale.SaleDate) != ShopClock.Today) throw new BusinessRuleException("Only today's sales can be voided. Use a return instead.");
        if (sale.Credit is not null)
        {
            if (await db.PaymentAllocations.AnyAsync(a => a.CreditSaleId == sale.Credit.Id, ct))
                throw new BusinessRuleException("Payments have been received against this sale. Reverse them first.");
            db.CreditSales.Remove(sale.Credit);
        }

        foreach (var group in sale.Items.Where(i => i.ProductId.HasValue).GroupBy(i => i.ProductId!.Value))
            await stock.ApplyAsync(new StockChange(group.Key, StockMovementType.SaleVoid, group.Sum(i => i.Quantity * i.UnitFactor),
                group.First().UnitCost / group.First().UnitFactor, "Sale", sale.Id, sale.SaleNo, Note: "Void: " + reason), ct);

        sale.Status = SaleStatus.Voided;
        sale.VoidReason = reason;
        sale.BalanceAmount = 0;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return await GetAsync(id, ct);
    }

    // FR-SL-30: returned value first reduces the customer's unpaid balance on this sale; the rest is refunded
    public async Task<ReturnResult> ReturnAsync(int id, ReturnRequest r, CancellationToken ct)
    {
        if (r.Items.Count == 0 || r.Items.Any(i => i.Quantity <= 0)) throw new BusinessRuleException("Choose items and quantities to return.");
        var app = await settings.GetAsync(ct);
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        var sale = await db.Sales.Include(s => s.Items).Include(s => s.Credit).FirstOrDefaultAsync(s => s.Id == id, ct)
                   ?? throw new NotFoundException(nameof(Sale), id);
        if (sale.Status is SaleStatus.Voided or SaleStatus.Returned) throw new BusinessRuleException("Nothing left to return on this sale.");

        var restock = new Dictionary<int, decimal>();
        var ret = new SalesReturn { ReturnNo = await numbers.NextAsync("Return", app.Numbering.ReturnPrefix, ct: ct), SaleId = sale.Id, Reason = r.Reason };
        foreach (var input in r.Items)
        {
            var item = sale.Items.FirstOrDefault(i => i.Id == input.SaleItemId) ?? throw new BusinessRuleException("Item is not on this sale.");
            if (input.Quantity > item.Quantity - item.ReturnedQuantity)
                throw new BusinessRuleException($"Only {item.Quantity - item.ReturnedQuantity:0.###} of this item can be returned.");

            // Value at the price actually paid, including its share of the bill discount
            var share = sale.Subtotal == 0 ? 0 : sale.Discount * item.LineTotal / sale.Subtotal;
            var amount = Math.Round((item.LineTotal - share) / item.Quantity * input.Quantity, 2);
            item.ReturnedQuantity += input.Quantity;
            ret.Items.Add(new SalesReturnItem { SaleItemId = item.Id, ProductId = item.ProductId, Quantity = input.Quantity, Amount = amount, Restock = input.Restock && item.ProductId.HasValue });
            if (input.Restock && item.ProductId is int productId) restock[productId] = restock.GetValueOrDefault(productId) + input.Quantity * item.UnitFactor;
            ret.Amount += amount;
        }

        if (sale.Credit is { Status: CreditStatus.Unpaid or CreditStatus.PartiallyPaid } credit && credit.Balance > 0)
        {
            ret.CreditedToAccount = Math.Min(credit.Balance, ret.Amount);
            credit.ReturnCredit += ret.CreditedToAccount;
            ReceivablesService.Recalculate(credit);
            sale.BalanceAmount = credit.Balance;
        }
        ret.CashRefund = ret.Amount - ret.CreditedToAccount;
        sale.ReturnedAmount += ret.Amount;
        sale.Status = sale.Items.All(i => i.ReturnedQuantity >= i.Quantity) ? SaleStatus.Returned : SaleStatus.PartiallyReturned;
        db.SalesReturns.Add(ret);
        await db.SaveChangesAsync(ct);

        foreach (var (productId, baseQty) in restock)
        {
            var first = sale.Items.First(i => i.ProductId == productId);
            await stock.ApplyAsync(new StockChange(productId, StockMovementType.SalesReturn, baseQty,
                first.UnitCost / first.UnitFactor, "SalesReturn", ret.Id, ret.ReturnNo, Note: r.Reason), ct);
        }

        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return new ReturnResult(ret.ReturnNo, ret.Amount, ret.CreditedToAccount, ret.CashRefund, await GetAsync(id, ct));
    }
}
