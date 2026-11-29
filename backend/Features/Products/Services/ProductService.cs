using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Catalog.Services;
using ShopManagement.Api.Features.Inventory.Services;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Shared.CurrentUser;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Numbering;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Settings;
using ShopManagement.Api.Features.Shared.Storage;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Products.Services;

public class ProductService(
    AppDbContext db,
    StockService stock,
    NumberSequenceService numbers,
    SettingsService settings,
    IFileStorage storage,
    ICurrentUser currentUser)
{
    // No 0/O/1/I/L so codes are easy to read and type
    private const string QrAlphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";

    public async Task<PagedResult<ProductListItem>> ListAsync(ProductQuery query, CancellationToken ct)
    {
        var q = Filter(db.Products.AsNoTracking(), query);
        var canSeeCost = currentUser.CanSeeCost;

        q = query.Sort switch
        {
            "stock" => q.OrderBy(p => p.StockQuantity),
            "-stock" => q.OrderByDescending(p => p.StockQuantity),
            "price" => q.OrderBy(p => p.SellingPrice),
            "-price" => q.OrderByDescending(p => p.SellingPrice),
            "sku" => q.OrderBy(p => p.Sku),
            "-created" => q.OrderByDescending(p => p.Id),
            _ => q.OrderBy(p => p.Name)
        };

        return await q.Select(p => new ProductListItem(
                p.Id, p.Sku, p.Name,
                p.Brand != null ? p.Brand.Name : null,
                p.Category != null ? p.Category.Name : null,
                p.ProductType != null ? p.ProductType.Name : null,
                p.Unit != null ? p.Unit.Symbol : null,
                p.StockQuantity, p.ReorderLevel,
                p.StockQuantity <= 0 ? StockStatus.Out : p.StockQuantity <= p.ReorderLevel ? StockStatus.Low : StockStatus.InStock,
                p.SellingPrice, p.MinSellingPrice, p.GaragePrice,
                canSeeCost ? p.CostPrice : null,
                canSeeCost && p.SellingPrice > 0 ? Math.Round((p.SellingPrice - p.CostPrice) / p.SellingPrice * 100, 1) : null,
                p.ShelfLocation, p.Status, p.PhotoStorageKey != null, p.QrCode,
                p.SellUnits.OrderBy(u => u.DisplayOrder).Select(u => new SellUnitDto(u.Id, u.Label, u.Factor, u.SellingPrice, u.MinSellingPrice,
                    canSeeCost ? Math.Round(p.CostPrice * u.Factor, 2) : null)).ToList()))
            .ToPagedAsync(query, ct);
    }

    private IQueryable<Product> Filter(IQueryable<Product> q, ProductQuery query)
    {
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var s = $"%{query.Search.Trim()}%";
            q = q.Where(p => EF.Functions.ILike(p.Name, s) || EF.Functions.ILike(p.Sku, s) ||
                             (p.Barcode != null && EF.Functions.ILike(p.Barcode, s)) ||
                             (p.Brand != null && EF.Functions.ILike(p.Brand.Name, s)) ||
                             p.PartNumbers.Any(n => EF.Functions.ILike(n.PartNumber, s)) ||
                             p.AttributeValues.Any(v => v.AttributeDefinition.IsSearchable && EF.Functions.ILike(v.Value, s)) ||
                             // "Axio", "toyota axio" or "1NZ" finds the parts that fit that vehicle
                             p.Vehicles.Any(v => EF.Functions.ILike(v.Vehicle.Make + " " + v.Vehicle.Model, s) ||
                                                 (v.Vehicle.EngineCode != null && EF.Functions.ILike(v.Vehicle.EngineCode, s))) ||
                             // Filters: "hiace" or "toyota hiace" finds the filter from its price-list applications; "c1121" its maker code
                             (p.FilterCatalogItem != null && (EF.Functions.ILike(p.FilterCatalogItem.MakeGroup + " " + p.FilterCatalogItem.Applications, s) ||
                                                             EF.Functions.ILike(p.FilterCatalogItem.Applications, s) ||
                                                             EF.Functions.ILike(p.FilterCatalogItem.PartNo, s) ||
                                                             (p.FilterCatalogItem.MakerNo != null && EF.Functions.ILike(p.FilterCatalogItem.MakerNo, s)))));
        }
        if (query.CategoryId is not null)
        {
            q = q.Where(p => p.CategoryId == query.CategoryId.Value);
        }
        if (query.ProductTypeId is not null) q = q.Where(p => p.ProductTypeId == query.ProductTypeId);
        if (query.BrandId is not null) q = q.Where(p => p.BrandId == query.BrandId);
        if (query.UnitIds.Count > 0) q = q.Where(p => p.UnitId != null && query.UnitIds.Contains(p.UnitId.Value));
        if (query.VehicleId is not null) q = q.Where(p => p.Vehicles.Any(v => v.VehicleId == query.VehicleId));
        if (query.Status is not null) q = q.Where(p => p.Status == query.Status);
        q = query.StockStatus switch
        {
            StockStatus.Out => q.Where(p => p.StockQuantity <= 0),
            StockStatus.Low => q.Where(p => p.StockQuantity > 0 && p.StockQuantity <= p.ReorderLevel),
            StockStatus.InStock => q.Where(p => p.StockQuantity > p.ReorderLevel),
            _ => q
        };
        if (query.AttributeId is not null && !string.IsNullOrWhiteSpace(query.AttributeValue))
        {
            var value = query.AttributeValue.Trim();
            q = q.Where(p => p.AttributeValues.Any(v => v.AttributeDefinitionId == query.AttributeId &&
                                                        (v.Value == value || EF.Functions.ILike(v.Value, "%" + value + "%"))));
        }
        return q;
    }

    public async Task<ProductDetail> GetAsync(int id, CancellationToken ct)
    {
        var p = await db.Products.AsNoTracking()
            .Include(x => x.ProductType).ThenInclude(t => t!.Attributes)
            .Include(x => x.Category).Include(x => x.Brand).Include(x => x.Unit).Include(x => x.Supplier).Include(x => x.FilterCatalogItem)
            .Include(x => x.AttributeValues).ThenInclude(v => v.AttributeDefinition)
            .Include(x => x.PartNumbers)
            .Include(x => x.Vehicles).ThenInclude(v => v.Vehicle)
            .Include(x => x.SellUnits)
            .AsSplitQuery()
            .FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException(nameof(Product), id);

        var canSeeCost = currentUser.CanSeeCost;
        var appSettings = await settings.GetAsync(ct);

        var lastPurchase = await db.PurchaseInvoiceLines.AsNoTracking()
            .Where(l => l.ProductId == id && l.PurchaseInvoice.Status == PurchaseInvoiceStatus.Posted)
            .OrderByDescending(l => l.PurchaseInvoice.InvoiceDate).ThenByDescending(l => l.Id)
            .Select(l => new LastPurchaseDto(l.PurchaseInvoice.Supplier.Name, l.PurchaseInvoice.InvoiceDate,
                canSeeCost ? Math.Round(l.RatePerPack / (l.UnitFactor == 0 ? 1 : l.UnitFactor), 2) : null,
                l.PurchaseInvoice.SupplierInvoiceNo))
            .FirstOrDefaultAsync(ct);

        var recentSales = await db.SaleItems.AsNoTracking()
            .Where(i => i.ProductId == id && i.Sale.Status != SaleStatus.Voided)
            .OrderByDescending(i => i.Sale.SaleDate).Take(10)
            .Select(i => new LastSaleDto(i.SaleId, i.Sale.SaleNo, i.Sale.SaleDate, i.Quantity * i.UnitFactor, i.UnitPrice / i.UnitFactor,
                i.Sale.Customer != null ? i.Sale.Customer.Name : null))
            .ToListAsync(ct);

        // Show every active attribute of the type, plus values of attributes no longer on the type
        var definitions = p.ProductType?.Attributes.Where(a => a.IsActive).ToList() ?? [];
        var attributes = definitions.OrderBy(a => a.DisplayOrder)
            .Select(a => new ProductAttributeDto(a.Id, a.Name, a.Code, a.DataType, a.Unit,
                p.AttributeValues.FirstOrDefault(v => v.AttributeDefinitionId == a.Id)?.Value, a.ShowOnQr, a.ShowOnLabel, true))
            .Concat(p.AttributeValues.Where(v => definitions.All(d => d.Id != v.AttributeDefinitionId))
                .Select(v => new ProductAttributeDto(v.AttributeDefinitionId, v.AttributeDefinition.Name, v.AttributeDefinition.Code,
                    v.AttributeDefinition.DataType, v.AttributeDefinition.Unit, v.Value, v.AttributeDefinition.ShowOnQr,
                    v.AttributeDefinition.ShowOnLabel, false)))
            .ToList();

        return new ProductDetail(
            p.Id, p.Sku, p.Name, p.Barcode, p.Description, p.Status,
            p.ProductTypeId, p.ProductType?.Name, p.CategoryId, p.Category?.Name, p.BrandId, p.Brand?.Name,
            p.UnitId, p.Unit?.Name, p.Unit?.Symbol, p.Unit?.AllowsDecimal ?? false, p.SupplierId, p.Supplier?.Name,
            p.FilterCatalogItem is { } f ? new FilterCatalogItemDto(f.Id, f.Brand, f.Kind, f.PartNo, f.MakerNo, f.CrossReference, f.MakeGroup,
                f.Applications, f.ListPrice, f.Source, []) : null,
            p.PurchaseUnitName, p.PurchaseUnitFactor,
            canSeeCost ? p.CostPrice : null, p.SellingPrice, p.MinSellingPrice, p.GaragePrice,
            canSeeCost ? Margin(p) : null, PriceRange(p), p.IsTaxable,
            p.StockQuantity, p.ReorderLevel, p.ReorderQuantity, StockStatusOf(p), p.ShelfLocation,
            p.WarrantyMonths, p.ProductType?.TracksExpiry ?? false, p.ProductType?.HasVehicleCompatibility ?? false,
            p.QrCode, appSettings.Qr.BaseUrl + p.QrCode, p.PhotoStorageKey != null,
            attributes,
            p.PartNumbers.Select(n => new PartNumberDto(n.PartNumber, n.Kind)).ToList(),
            p.Vehicles.Select(v => ReferenceDataService.ToDto(v.Vehicle)).OrderBy(v => v.Label).ToList(),
            p.SellUnits.OrderBy(u => u.DisplayOrder).Select(u => new SellUnitDto(u.Id, u.Label, u.Factor, u.SellingPrice, u.MinSellingPrice,
                canSeeCost ? Math.Round(p.CostPrice * u.Factor, 2) : null)).ToList(),
            lastPurchase, recentSales, p.CreatedAt, p.ProductCatalogItemId);
    }

    public async Task<ProductDetail> CreateAsync(SaveProductRequest request, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(ct);

        var product = new Product
        {
            Name = request.Name.Trim(),
            Sku = string.IsNullOrWhiteSpace(request.Sku) ? await NextSkuAsync(request.CategoryId, request.ProductTypeId, ct) : request.Sku.Trim().ToUpperInvariant(),
            QrCode = await NewQrCodeAsync(ct)
        };
        db.Products.Add(product);
        await ApplyAsync(product, request, isNew: true, ct);
        await db.SaveChangesAsync(ct);

        if (request.OpeningStock is > 0)
        {
            await stock.ApplyAsync(new StockChange(product.Id, StockMovementType.OpeningBalance, request.OpeningStock.Value,
                product.CostPrice, "Product", product.Id, string.IsNullOrWhiteSpace(request.OpeningReference) ? product.Sku : request.OpeningReference.Trim(),
                Note: string.IsNullOrWhiteSpace(request.OpeningReference) ? "Opening stock" : $"Opening stock from invoice {request.OpeningReference.Trim()}"), ct);
            await db.SaveChangesAsync(ct);
        }

        await tx.CommitAsync(ct);
        return await GetAsync(product.Id, ct);
    }

    public async Task<ProductDetail> UpdateAsync(int id, SaveProductRequest request, CancellationToken ct)
    {
        var product = await db.Products
            .Include(p => p.AttributeValues).Include(p => p.PartNumbers).Include(p => p.Vehicles).Include(p => p.SellUnits)
            .FirstOrDefaultAsync(p => p.Id == id, ct) ?? throw new NotFoundException(nameof(Product), id);

        if (!string.IsNullOrWhiteSpace(request.Sku)) product.Sku = request.Sku.Trim().ToUpperInvariant();
        product.Name = request.Name.Trim();
        await ApplyAsync(product, request, isNew: false, ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task ApplyAsync(Product product, SaveProductRequest r, bool isNew, CancellationToken ct)
    {
        ProductType? type = null;
        if (r.ProductTypeId is not null)
        {
            type = await db.ProductTypes.Include(t => t.Attributes).FirstOrDefaultAsync(t => t.Id == r.ProductTypeId, ct)
                   ?? throw new BusinessRuleException("Product type not found.");
        }

        // FR-PR-14: changing type must not silently lose attribute values
        if (!isNew && product.ProductTypeId != r.ProductTypeId && product.AttributeValues.Count > 0 && !r.ConfirmTypeChange)
        {
            var kept = type?.Attributes.Select(a => a.Id).ToHashSet() ?? [];
            if (product.AttributeValues.Any(v => !kept.Contains(v.AttributeDefinitionId)))
                throw new BusinessRuleException("Changing the product type will remove some attribute values. Confirm to continue.", "confirm_type_change");
        }

        var isOilFilter = type?.Name.Contains("oil filter", StringComparison.OrdinalIgnoreCase) == true;
        if (!isOilFilter && r.FilterCatalogItemId is int filterId)
            isOilFilter = await db.FilterCatalog.AnyAsync(f => f.Id == filterId && f.Kind == FilterKind.Oil, ct);
        ValidatePrices(product, r, isOilFilter);

        if (r.UnitId is not null && !await db.Units.AnyAsync(u => u.Id == r.UnitId, ct)) throw new BusinessRuleException("Unit not found.");
        if (r.BrandId is not null && !await db.Brands.AnyAsync(b => b.Id == r.BrandId, ct)) throw new BusinessRuleException("Brand not found.");
        if (r.SupplierId is not null && !await db.Suppliers.AnyAsync(s => s.Id == r.SupplierId, ct)) throw new BusinessRuleException("Supplier not found.");
        if (r.FilterCatalogItemId is not null && !await db.FilterCatalog.AnyAsync(f => f.Id == r.FilterCatalogItemId, ct))
            throw new BusinessRuleException("That filter is not in the filter list.");
        if (r.ProductCatalogItemId is not null && !await db.ProductCatalog.AnyAsync(i => i.Id == r.ProductCatalogItemId, ct))
            throw new BusinessRuleException("That product is not in the Product creation list.");
        if (r.PurchaseUnitFactor is <= 0) throw new BusinessRuleException("Purchase unit conversion must be greater than zero.");

        if (!isNew) RecordPriceChanges(product, r);

        product.Barcode = string.IsNullOrWhiteSpace(r.Barcode) ? null : r.Barcode.Trim();
        product.Description = r.Description;
        product.Status = r.Status;
        product.ProductTypeId = r.ProductTypeId;
        product.CategoryId = r.CategoryId ?? type?.CategoryId;
        product.BrandId = r.BrandId;
        product.SupplierId = r.SupplierId;
        product.FilterCatalogItemId = r.FilterCatalogItemId;
        product.ProductCatalogItemId = r.ProductCatalogItemId;
        product.UnitId = r.UnitId ?? product.UnitId ?? 1;
        product.PurchaseUnitName = string.IsNullOrWhiteSpace(r.PurchaseUnitName) ? null : r.PurchaseUnitName.Trim();
        product.PurchaseUnitFactor = product.PurchaseUnitName is null ? null : r.PurchaseUnitFactor;
        product.CostPrice = r.CostPrice;
        product.SellingPrice = r.SellingPrice;
        product.MinSellingPrice = r.MinSellingPrice;
        product.GaragePrice = r.GaragePrice;
        product.IsTaxable = r.IsTaxable;
        product.ReorderLevel = r.ReorderLevel;
        product.ReorderQuantity = r.ReorderQuantity;
        product.ShelfLocation = r.ShelfLocation;
        product.WarrantyMonths = r.WarrantyMonths;


        ApplyAttributes(product, type, r.Attributes);

        // Part numbers (FR-PR-11)
        product.PartNumbers.Clear();
        foreach (var n in r.PartNumbers.Where(n => !string.IsNullOrWhiteSpace(n.PartNumber))
                     .DistinctBy(n => n.PartNumber.Trim().ToUpperInvariant()))
            product.PartNumbers.Add(new ProductPartNumber { PartNumber = n.PartNumber.Trim().ToUpperInvariant(), Kind = n.Kind });

        // Compatible vehicles
        var vehicleIds = r.VehicleIds.Distinct().ToList();
        if (vehicleIds.Count > 0 && await db.Vehicles.CountAsync(v => vehicleIds.Contains(v.Id), ct) != vehicleIds.Count)
            throw new BusinessRuleException("One or more vehicles were not found.");
        product.Vehicles.Clear();
        foreach (var vid in vehicleIds) product.Vehicles.Add(new ProductVehicle { VehicleId = vid });

        ApplySellUnits(product, r);
    }

    // Extra selling units (e.g. 100 ml of an oil kept in litres); existing ones are updated so sales keep their link
    private void ApplySellUnits(Product product, SaveProductRequest r)
    {
        var inputs = r.SellUnits.Where(u => !string.IsNullOrWhiteSpace(u.Label)).ToList();
        var errors = new List<string>();
        if (inputs.GroupBy(u => u.Label.Trim().ToLowerInvariant()).Any(g => g.Count() > 1)) errors.Add("Each selling unit needs a different name.");
        foreach (var u in inputs)
        {
            if (u.Factor <= 0) errors.Add($"{u.Label}: enter how much of the main unit it contains.");
            if (u.SellingPrice <= 0) errors.Add($"{u.Label}: selling price is required.");
            if (u.MinSellingPrice is not null && u.MinSellingPrice > u.SellingPrice) errors.Add($"{u.Label}: minimum price must not be higher than the selling price.");
            var min = u.MinSellingPrice ?? u.SellingPrice;
            if (r.CostPrice > 0 && u.Factor > 0 && min < r.CostPrice * u.Factor && !currentUser.IsAdmin)
                errors.Add($"{u.Label}: minimum price is below cost (LKR {r.CostPrice * u.Factor:N2}). Only an Admin can save this.");
        }
        if (errors.Count > 0) throw new BusinessRuleException(string.Join(" ", errors), "invalid_sell_units");

        var keep = inputs.Where(u => u.Id is not null).Select(u => u.Id!.Value).ToHashSet();
        foreach (var old in product.SellUnits.Where(u => !keep.Contains(u.Id)).ToList()) product.SellUnits.Remove(old);

        var order = 0;
        foreach (var u in inputs)
        {
            var unit = u.Id is null ? null : product.SellUnits.FirstOrDefault(x => x.Id == u.Id);
            if (unit is null)
            {
                unit = new ProductSellUnit { Label = u.Label.Trim() };
                product.SellUnits.Add(unit);
            }
            else if (product.Id != 0)
            {
                if (unit.SellingPrice != u.SellingPrice)
                    db.PriceHistory.Add(new PriceHistory { ProductId = product.Id, Field = $"Selling ({u.Label.Trim()})", OldValue = unit.SellingPrice, NewValue = u.SellingPrice, Reason = r.PriceChangeReason });
                if (unit.MinSellingPrice != u.MinSellingPrice)
                    db.PriceHistory.Add(new PriceHistory { ProductId = product.Id, Field = $"Minimum ({u.Label.Trim()})", OldValue = unit.MinSellingPrice, NewValue = u.MinSellingPrice, Reason = r.PriceChangeReason });
            }
            unit.Label = u.Label.Trim();
            unit.Factor = u.Factor;
            unit.SellingPrice = u.SellingPrice;
            unit.MinSellingPrice = u.MinSellingPrice;
            unit.DisplayOrder = ++order;
        }
    }

    private void ValidatePrices(Product product, SaveProductRequest r, bool isOilFilter = false)
    {
        if (r.SellingPrice <= 0 && r.Status == ProductStatus.Active)
            throw new BusinessRuleException("Selling price is required for active products.");
        if (r.MinSellingPrice is not null && r.MinSellingPrice > r.SellingPrice)
            throw new BusinessRuleException("Minimum selling price must not be higher than the selling price."); // FR-PR-01
        if (r.MinSellingPrice is < 0 || r.GaragePrice is < 0)
            throw new BusinessRuleException("Prices cannot be negative.");
        if (r.GaragePrice is not null && r.MinSellingPrice is not null && r.GaragePrice < r.MinSellingPrice)
            throw new BusinessRuleException("Garage price must not be lower than the minimum selling price.");

        // FR-PR-02: below-cost minimum only by Admin
        var effectiveMin = r.MinSellingPrice ?? r.SellingPrice;
        var priceChanged = product.Id == 0 || product.MinSellingPrice != r.MinSellingPrice || product.SellingPrice != r.SellingPrice || product.CostPrice != r.CostPrice;
        if (!isOilFilter && priceChanged && r.CostPrice > 0 && effectiveMin < r.CostPrice && !currentUser.IsAdmin)
            throw new BusinessRuleException("The minimum selling price is below cost. Only an Admin can save this.", "below_cost");
    }

    private void RecordPriceChanges(Product p, SaveProductRequest r)
    {
        void Track(string field, decimal? oldValue, decimal? newValue)
        {
            if (oldValue != newValue)
                db.PriceHistory.Add(new PriceHistory { ProductId = p.Id, Field = field, OldValue = oldValue, NewValue = newValue, Reason = r.PriceChangeReason });
        }
        Track("Cost", p.CostPrice, r.CostPrice);
        Track("Selling", p.SellingPrice, r.SellingPrice);
        Track("Minimum", p.MinSellingPrice, r.MinSellingPrice);
        Track("Garage", p.GaragePrice, r.GaragePrice);
    }

    // FR-PC-21: values validated against the type's attribute definitions on the server
    private static void ApplyAttributes(Product product, ProductType? type, Dictionary<int, string?> input)
    {
        var definitions = type?.Attributes.Where(a => a.IsActive).ToDictionary(a => a.Id) ?? [];
        var errors = new List<string>();

        foreach (var def in definitions.Values)
        {
            var raw = input.GetValueOrDefault(def.Id)?.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                if (def.IsRequired) errors.Add($"{def.Name} is required.");
                continue;
            }
            var error = ValidateAttribute(def, raw);
            if (error is not null) errors.Add(error);
        }
        if (errors.Count > 0) throw new BusinessRuleException(string.Join(" ", errors), "invalid_attributes");

        // Values for inactive or removed attributes are kept; values for this type's attributes are replaced
        product.AttributeValues.Where(v => definitions.ContainsKey(v.AttributeDefinitionId) || (type is not null && type.Attributes.All(a => a.Id != v.AttributeDefinitionId)))
            .ToList().ForEach(v => product.AttributeValues.Remove(v));

        foreach (var def in definitions.Values)
        {
            var raw = input.GetValueOrDefault(def.Id)?.Trim();
            if (!string.IsNullOrEmpty(raw))
                product.AttributeValues.Add(new ProductAttributeValue { AttributeDefinitionId = def.Id, Value = Normalize(def, raw) });
        }
    }

    private static string? ValidateAttribute(AttributeDefinition def, string raw)
    {
        switch (def.DataType)
        {
            case AttributeDataType.Number:
            case AttributeDataType.Decimal:
                if (!decimal.TryParse(raw, NumberStyles.Number, CultureInfo.InvariantCulture, out var number))
                    return $"{def.Name} must be a number.";
                if (def.DataType == AttributeDataType.Number && number != Math.Floor(number))
                    return $"{def.Name} must be a whole number.";
                if (def.MinValue is not null && number < def.MinValue) return $"{def.Name} must be at least {def.MinValue:0.##}.";
                if (def.MaxValue is not null && number > def.MaxValue) return $"{def.Name} must be at most {def.MaxValue:0.##}.";
                break;
            case AttributeDataType.Boolean:
                if (!bool.TryParse(raw, out _)) return $"{def.Name} must be true or false.";
                break;
            case AttributeDataType.Date:
                if (!DateOnly.TryParse(raw, CultureInfo.InvariantCulture, out _)) return $"{def.Name} must be a date (yyyy-MM-dd).";
                break;
            case AttributeDataType.Select:
                if (!def.Options.Contains(raw, StringComparer.OrdinalIgnoreCase)) return $"{def.Name}: '{raw}' is not one of the options.";
                break;
            case AttributeDataType.MultiSelect:
                var bad = raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
                    .Where(v => !def.Options.Contains(v, StringComparer.OrdinalIgnoreCase)).ToList();
                if (bad.Count > 0) return $"{def.Name}: '{string.Join(", ", bad)}' not in the options.";
                break;
        }
        if (def.Pattern is not null && def.DataType == AttributeDataType.Text && !Regex.IsMatch(raw, def.Pattern))
            return $"{def.Name} has an invalid format.";
        return null;
    }

    private static string Normalize(AttributeDefinition def, string raw) => def.DataType switch
    {
        AttributeDataType.Select => def.Options.First(o => o.Equals(raw, StringComparison.OrdinalIgnoreCase)),
        AttributeDataType.MultiSelect => string.Join(", ", raw.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .Select(v => def.Options.First(o => o.Equals(v, StringComparison.OrdinalIgnoreCase)))),
        AttributeDataType.Boolean => bool.Parse(raw).ToString().ToLowerInvariant(),
        _ => raw
    };

    // FR-PR-12
    public async Task<IReadOnlyList<DuplicateCandidate>> FindDuplicatesAsync(string? name, string? partNumber, int? brandId, int? excludeId, CancellationToken ct)
    {
        var results = new List<DuplicateCandidate>();
        if (!string.IsNullOrWhiteSpace(name))
        {
            var n = name.Trim().ToLower();
            results.AddRange(await db.Products.AsNoTracking().Where(p => p.Id != excludeId && p.Name.ToLower() == n)
                .Select(p => new DuplicateCandidate(p.Id, p.Sku, p.Name, "Same name")).ToListAsync(ct));
        }
        if (!string.IsNullOrWhiteSpace(partNumber))
        {
            var pn = partNumber.Trim().ToUpperInvariant();
            results.AddRange(await db.Products.AsNoTracking()
                .Where(p => p.Id != excludeId && (brandId == null || p.BrandId == brandId) && p.PartNumbers.Any(x => x.PartNumber == pn))
                .Select(p => new DuplicateCandidate(p.Id, p.Sku, p.Name, "Same brand and part number")).ToListAsync(ct));
        }
        return results.DistinctBy(r => r.Id).ToList();
    }

    // FR-PR-16
    public async Task<ProductDetail> CloneAsync(int id, CancellationToken ct)
    {
        var source = await GetAsync(id, ct);
        var request = new SaveProductRequest
        {
            Name = source.Name + " (copy)",
            Description = source.Description,
            Status = ProductStatus.Draft,
            ProductTypeId = source.ProductTypeId,
            CategoryId = source.CategoryId,
            BrandId = source.BrandId,
            UnitId = source.UnitId,
            SupplierId = source.SupplierId,
            FilterCatalogItemId = source.Filter?.Id,
            PurchaseUnitName = source.PurchaseUnitName,
            PurchaseUnitFactor = source.PurchaseUnitFactor,
            CostPrice = (await db.Products.Where(p => p.Id == id).Select(p => p.CostPrice).FirstAsync(ct)),
            SellingPrice = source.SellingPrice,
            MinSellingPrice = source.MinSellingPrice,
            GaragePrice = source.GaragePrice,
            IsTaxable = source.IsTaxable,
            ReorderLevel = source.ReorderLevel,
            ReorderQuantity = source.ReorderQuantity,
            ShelfLocation = source.ShelfLocation,
            WarrantyMonths = source.WarrantyMonths,
            Attributes = source.Attributes.Where(a => a.IsActive && a.Value != null).ToDictionary(a => a.AttributeId, a => a.Value),
            VehicleIds = source.Vehicles.Select(v => v.Id).ToList(),
            SellUnits = source.SellUnits.Select(u => new SellUnitInput(null, u.Label, u.Factor, u.SellingPrice, u.MinSellingPrice)).ToList()
        };
        return await CreateAsync(request, ct);
    }

    public async Task SetStatusAsync(int id, ProductStatus status, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Product), id);
        if (status == ProductStatus.Active && product.SellingPrice <= 0)
            throw new BusinessRuleException("Set a selling price before activating this product.");
        product.Status = status;
        await db.SaveChangesAsync(ct);
    }

    // FR-PR-15: delete only when never used
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Product), id);
        if (await db.SaleItems.AnyAsync(i => i.ProductId == id, ct) ||
            await db.PurchaseInvoiceLines.AnyAsync(l => l.ProductId == id, ct) ||
            await db.StockMovements.AnyAsync(m => m.ProductId == id && m.Type != StockMovementType.OpeningBalance && m.Type != StockMovementType.Adjustment, ct))
            throw new BusinessRuleException($"{product.Name} has sales or purchases, so it can't be deleted. Mark it inactive instead.", "in_use");
        // Registered by mistake: its opening stock, price history and supplier mappings go with it
        db.StockMovements.RemoveRange(db.StockMovements.Where(m => m.ProductId == id));
        db.PriceHistory.RemoveRange(db.PriceHistory.Where(h => h.ProductId == id));
        db.SupplierItemMappings.RemoveRange(db.SupplierItemMappings.Where(m => m.ProductId == id));
        db.Products.Remove(product);
        await SafeDelete.SaveAsync(db, $"{product.Name} is still used elsewhere. Mark it inactive instead.", ct);
    }

    public async Task<IReadOnlyList<PriceHistoryDto>> PriceHistoryAsync(int id, CancellationToken ct)
    {
        var canSeeCost = currentUser.CanSeeCost;
        return await db.PriceHistory.AsNoTracking()
            .Where(h => h.ProductId == id && (canSeeCost || h.Field != "Cost"))
            .OrderByDescending(h => h.CreatedAt).Take(100)
            .Select(h => new PriceHistoryDto(h.Field, h.OldValue, h.NewValue, h.Reason, h.CreatedAt,
                db.Users.Where(u => u.Id == h.CreatedById).Select(u => u.FullName).FirstOrDefault()))
            .ToListAsync(ct);
    }

    // FR-PR-06
    public async Task<int> BulkPriceUpdateAsync(BulkPriceUpdateRequest r, CancellationToken ct)
    {
        if (r.Percent is null == r.Amount is null) throw new BusinessRuleException("Give either a percentage or an amount.");
        if (r.CategoryId is null && r.BrandId is null && r.ProductTypeId is null)
            throw new BusinessRuleException("Choose a category, brand or product type.");

        var q = Filter(db.Products, new ProductQuery { CategoryId = r.CategoryId, BrandId = r.BrandId, ProductTypeId = r.ProductTypeId });
        var products = await q.Where(p => p.Status != ProductStatus.Inactive).Include(p => p.SellUnits).ToListAsync(ct);
        var roundTo = r.RoundTo <= 0 ? 1 : r.RoundTo;

        decimal Adjust(decimal price) =>
            Math.Round((r.Percent is not null ? price * (1 + r.Percent.Value / 100) : price + r.Amount!.Value) / roundTo, MidpointRounding.AwayFromZero) * roundTo;

        foreach (var p in products)
        {
            var newSelling = Adjust(p.SellingPrice);
            var newMin = r.ApplyToMinPrice && p.MinSellingPrice is not null ? Adjust(p.MinSellingPrice.Value) : p.MinSellingPrice;
            if (newMin > newSelling) newMin = newSelling;
            if (newSelling <= 0) continue;

            db.PriceHistory.Add(new PriceHistory { ProductId = p.Id, Field = "Selling", OldValue = p.SellingPrice, NewValue = newSelling, Reason = r.Reason ?? "Bulk update" });
            if (newMin != p.MinSellingPrice)
                db.PriceHistory.Add(new PriceHistory { ProductId = p.Id, Field = "Minimum", OldValue = p.MinSellingPrice, NewValue = newMin, Reason = r.Reason ?? "Bulk update" });
            p.SellingPrice = newSelling;
            p.MinSellingPrice = newMin;
            if (r.Percent is not null)
                foreach (var u in p.SellUnits)
                {
                    u.SellingPrice = Adjust(u.SellingPrice);
                    if (r.ApplyToMinPrice && u.MinSellingPrice is not null) u.MinSellingPrice = Math.Min(Adjust(u.MinSellingPrice.Value), u.SellingPrice);
                }
        }
        await db.SaveChangesAsync(ct);
        return products.Count;
    }

    public async Task<ProductDetail> RegenerateQrAsync(int id, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Product), id);
        product.QrCode = await NewQrCodeAsync(ct);
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    public async Task SavePhotoAsync(int id, IFormFile file, CancellationToken ct)
    {
        var product = await db.Products.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Product), id);
        var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (ext is not (".jpg" or ".jpeg" or ".png" or ".webp")) throw new BusinessRuleException("Photo must be JPG, PNG or WebP.");
        if (file.Length > 5 * 1024 * 1024) throw new BusinessRuleException("Photo must be 5 MB or smaller.");
        await using var stream = file.OpenReadStream();
        product.PhotoStorageKey = await storage.SaveAsync(stream, "products", ext, ct);
        await db.SaveChangesAsync(ct);
    }

    public async Task<(Stream Stream, string ContentType)?> OpenPhotoAsync(int id, CancellationToken ct)
    {
        var key = await db.Products.Where(p => p.Id == id).Select(p => p.PhotoStorageKey).FirstOrDefaultAsync(ct);
        if (key is null) return null;
        var stream = await storage.OpenAsync(key, ct);
        if (stream is null) return null;
        var type = Path.GetExtension(key) switch { ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return (stream, type);
    }

    // Finds a product by QR code, barcode, SKU or part number (POS and scanner input)
    public async Task<int?> LookupAsync(string code, CancellationToken ct)
    {
        var c = code.Trim();
        // A full QR URL may be scanned: take the last path segment
        if (c.Contains('/')) c = c.TrimEnd('/')[(c.TrimEnd('/').LastIndexOf('/') + 1)..];
        var upper = c.ToUpperInvariant();
        return await db.Products.AsNoTracking()
            .Where(p => p.QrCode == upper || p.Barcode == c || p.Sku == upper || p.PartNumbers.Any(n => n.PartNumber == upper))
            .OrderBy(p => p.QrCode == upper ? 0 : p.Barcode == c ? 1 : p.Sku == upper ? 2 : 3)
            .Select(p => (int?)p.Id).FirstOrDefaultAsync(ct);
    }

    public async Task<string> ExportCsvAsync(ProductQuery query, CancellationToken ct)
    {
        query.PageSize = 500;
        var sb = new StringBuilder();
        var canSeeCost = currentUser.CanSeeCost;
        sb.AppendLine(canSeeCost
            ? "SKU,Name,Brand,Category,Type,Unit,Stock,ReorderLevel,SellingPrice,MinPrice,GaragePrice,CostPrice,Margin%,Location,Status,QrCode"
            : "SKU,Name,Brand,Category,Type,Unit,Stock,ReorderLevel,SellingPrice,MinPrice,GaragePrice,Location,Status,QrCode");
        for (var page = 1; ; page++)
        {
            query.Page = page;
            var result = await ListAsync(query, ct);
            foreach (var p in result.Items)
            {
                var cols = new List<object?> { p.Sku, p.Name, p.Brand, p.Category, p.ProductType, p.Unit, p.StockQuantity, p.ReorderLevel,
                    p.SellingPrice, p.MinSellingPrice, p.GaragePrice };
                if (canSeeCost) { cols.Add(p.CostPrice); cols.Add(p.MarginPercent); }
                cols.AddRange([p.ShelfLocation, p.Status, p.QrCode]);
                sb.AppendLine(string.Join(",", cols.Select(Csv)));
            }
            if (page * result.PageSize >= result.Total) break;
        }
        return sb.ToString();
    }

    // FR-PR-17: CSV import (Name,Sku,Type,Category,Brand,Supplier,Unit,CostPrice,SellingPrice,MinSellingPrice,ReorderLevel,OpeningStock,Barcode,ShelfLocation)
    public async Task<ImportResult> ImportCsvAsync(Stream csv, bool dryRun, CancellationToken ct)
    {
        using var reader = new StreamReader(csv);
        var header = (await reader.ReadLineAsync(ct))?.Split(',').Select(h => h.Trim().ToLowerInvariant()).ToList()
                     ?? throw new BusinessRuleException("The file is empty.");
        int Col(string name) => header.IndexOf(name.ToLowerInvariant());
        if (Col("name") < 0 || Col("sellingprice") < 0) throw new BusinessRuleException("Columns 'Name' and 'SellingPrice' are required.");

        var types = await db.ProductTypes.AsNoTracking().ToDictionaryAsync(t => t.Name.ToLower(), t => t.Id, ct);
        var categories = await db.Categories.AsNoTracking().GroupBy(c => c.Name.ToLower()).ToDictionaryAsync(g => g.Key, g => g.First().Id, ct);
        var brands = await db.Brands.AsNoTracking().ToDictionaryAsync(b => b.Name.ToLower(), b => b.Id, ct);
        var suppliers = await db.Suppliers.AsNoTracking().GroupBy(s => s.Name.ToLower()).ToDictionaryAsync(g => g.Key, g => g.First().Id, ct);
        var units = await db.Units.AsNoTracking().ToListAsync(ct);

        var rows = new List<ImportRow>();
        var created = 0;
        var line = 1;
        while (await reader.ReadLineAsync(ct) is { } text)
        {
            line++;
            if (string.IsNullOrWhiteSpace(text)) continue;
            var cells = ParseCsvLine(text);
            string? Cell(string name) { var i = Col(name); return i >= 0 && i < cells.Count && cells[i].Trim().Length > 0 ? cells[i].Trim() : null; }
            decimal? Dec(string name) => decimal.TryParse(Cell(name), NumberStyles.Number, CultureInfo.InvariantCulture, out var d) ? d : null;

            var name = Cell("name");
            try
            {
                int? Lookup(Dictionary<string, int> map, string col, string label)
                {
                    var v = Cell(col);
                    if (v is null) return null;
                    return map.TryGetValue(v.ToLower(), out var id) ? id : throw new BusinessRuleException($"{label} '{v}' not found.");
                }
                var unitName = Cell("unit");
                var unitId = unitName is null ? 1 : units.FirstOrDefault(u => u.Name.Equals(unitName, StringComparison.OrdinalIgnoreCase) || u.Symbol.Equals(unitName, StringComparison.OrdinalIgnoreCase))?.Id
                             ?? throw new BusinessRuleException($"Unit '{unitName}' not found.");
                var request = new SaveProductRequest
                {
                    Name = name ?? throw new BusinessRuleException("Name is required."),
                    Sku = Cell("sku"),
                    Barcode = Cell("barcode"),
                    ProductTypeId = Lookup(types, "type", "Product type"),
                    CategoryId = Lookup(categories, "category", "Category"),
                    BrandId = Lookup(brands, "brand", "Brand"),
                    SupplierId = Lookup(suppliers, "supplier", "Supplier"),
                    UnitId = unitId,
                    CostPrice = Dec("costprice") ?? 0,
                    SellingPrice = Dec("sellingprice") ?? throw new BusinessRuleException("SellingPrice is required."),
                    MinSellingPrice = Dec("minsellingprice"),
                    ReorderLevel = Dec("reorderlevel") ?? 0,
                    OpeningStock = Dec("openingstock"),
                    ShelfLocation = Cell("shelflocation"),
                    Status = ProductStatus.Active
                };
                if (request.ProductTypeId is not null)
                {
                    var required = await db.AttributeDefinitions.AnyAsync(a => a.ProductTypeId == request.ProductTypeId && a.IsRequired && a.IsActive, ct);
                    if (required) request = request with { Status = ProductStatus.Draft }; // attributes to be completed in the UI
                }
                if (dryRun)
                {
                    ValidatePrices(new Product { Name = "", Sku = "", QrCode = "" }, request);
                    rows.Add(new ImportRow(line, name, null, null));
                }
                else
                {
                    var product = await CreateWithoutRequiredAttributesAsync(request, ct);
                    rows.Add(new ImportRow(line, name, null, product));
                    created++;
                }
            }
            catch (Exception ex) when (ex is BusinessRuleException or DbUpdateException)
            {
                db.ChangeTracker.Clear();
                rows.Add(new ImportRow(line, name, ex is DbUpdateException ? "Duplicate SKU or barcode." : ex.Message, null));
            }
        }
        return new ImportResult(created, rows.Count(r => r.Error != null), rows, dryRun);
    }

    private async Task<int> CreateWithoutRequiredAttributesAsync(SaveProductRequest request, CancellationToken ct)
    {
        if (request.Status == ProductStatus.Draft && request.ProductTypeId is not null)
        {
            // Draft imports may miss required attributes; store without the type's validation, then set the type
            var typeId = request.ProductTypeId;
            var detail = await CreateAsync(request with { ProductTypeId = null, CategoryId = request.CategoryId ?? await db.ProductTypes.Where(t => t.Id == typeId).Select(t => (int?)t.CategoryId).FirstAsync(ct) }, ct);
            await db.Products.Where(p => p.Id == detail.Id).ExecuteUpdateAsync(s => s.SetProperty(p => p.ProductTypeId, typeId), ct);
            return detail.Id;
        }
        return (await CreateAsync(request, ct)).Id;
    }

    private static List<string> ParseCsvLine(string line)
    {
        var cells = new List<string>();
        var sb = new StringBuilder();
        var quoted = false;
        for (var i = 0; i < line.Length; i++)
        {
            var c = line[i];
            if (quoted)
            {
                if (c == '"' && i + 1 < line.Length && line[i + 1] == '"') { sb.Append('"'); i++; }
                else if (c == '"') quoted = false;
                else sb.Append(c);
            }
            else if (c == '"') quoted = true;
            else if (c == ',') { cells.Add(sb.ToString()); sb.Clear(); }
            else sb.Append(c);
        }
        cells.Add(sb.ToString());
        return cells;
    }

    private static string Csv(object? value)
    {
        var s = value switch { null => "", decimal d => d.ToString(CultureInfo.InvariantCulture), _ => value.ToString() ?? "" };
        return s.IndexOfAny([',', '"', '\n']) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;
    }

    private async Task<string> NextSkuAsync(int? categoryId, int? typeId, CancellationToken ct)
    {
        categoryId ??= typeId is null ? null : await db.ProductTypes.Where(t => t.Id == typeId).Select(t => (int?)t.CategoryId).FirstOrDefaultAsync(ct);
        var prefix = "PRD";
        if (categoryId is not null)
        {
            var all = await db.Categories.AsNoTracking().Select(c => new { c.Id, c.ParentId, c.Name }).ToListAsync(ct);
            var current = all.FirstOrDefault(c => c.Id == categoryId);
            while (current?.ParentId is not null) current = all.FirstOrDefault(c => c.Id == current.ParentId);
            prefix = current?.Name switch
            {
                { } n when n.Contains("Lubric", StringComparison.OrdinalIgnoreCase) => "LUB",
                { } n when n.Contains("Spare", StringComparison.OrdinalIgnoreCase) => "SPR",
                { } n when n.Contains("Accessor", StringComparison.OrdinalIgnoreCase) => "ACC",
                _ => "PRD"
            };
        }
        return await numbers.NextAsync("SKU-" + prefix, prefix + "-", yearly: false, ct: ct);
    }

    private async Task<string> NewQrCodeAsync(CancellationToken ct)
    {
        while (true)
        {
            var code = new string(Enumerable.Range(0, 8).Select(_ => QrAlphabet[RandomNumberGenerator.GetInt32(QrAlphabet.Length)]).ToArray());
            if (!await db.Products.AnyAsync(p => p.QrCode == code, ct)) return code;
        }
    }

    public static PriceRangeDto PriceRange(Product p) =>
        new(p.MinSellingPrice ?? p.SellingPrice, p.SellingPrice, p.GaragePrice, p.MinSellingPrice is null || p.MinSellingPrice == p.SellingPrice);

    private static decimal? Margin(Product p) =>
        p.SellingPrice > 0 ? Math.Round((p.SellingPrice - p.CostPrice) / p.SellingPrice * 100, 1) : null;

    private static StockStatus StockStatusOf(Product p) =>
        p.StockQuantity <= 0 ? StockStatus.Out : p.StockQuantity <= p.ReorderLevel ? StockStatus.Low : StockStatus.InStock;
}
