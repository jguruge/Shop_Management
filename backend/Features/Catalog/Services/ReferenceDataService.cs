using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Data;

namespace ShopManagement.Api.Features.Catalog.Services;

// Brands, units and the vehicle catalogue
public class ReferenceDataService(AppDbContext db)
{
    public async Task<IReadOnlyList<BrandDto>> BrandsAsync(CancellationToken ct) =>
        await db.Brands.AsNoTracking().OrderBy(b => b.Name)
            .Select(b => new BrandDto(b.Id, b.Name, b.Kind, b.Country, b.IsActive)).ToListAsync(ct);

    public async Task<BrandDto> SaveBrandAsync(int? id, SaveBrandRequest request, CancellationToken ct)
    {
        var brand = id is null
            ? db.Brands.Add(new Brand { Name = request.Name }).Entity
            : await db.Brands.FindAsync([id.Value], ct) ?? throw new NotFoundException(nameof(Brand), id);
        brand.Name = request.Name.Trim();
        brand.Kind = request.Kind;
        brand.Country = request.Country;
        brand.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return new BrandDto(brand.Id, brand.Name, brand.Kind, brand.Country, brand.IsActive);
    }

    public async Task<IReadOnlyList<UnitDto>> UnitsAsync(CancellationToken ct) =>
        await db.Units.AsNoTracking().OrderBy(u => u.Id)
            .Select(u => new UnitDto(u.Id, u.Name, u.Symbol, u.AllowsDecimal)).ToListAsync(ct);

    public async Task<UnitDto> SaveUnitAsync(int? id, SaveUnitRequest request, CancellationToken ct)
    {
        var unit = id is null
            ? db.Units.Add(new Unit { Name = request.Name, Symbol = request.Symbol }).Entity
            : await db.Units.FindAsync([id.Value], ct) ?? throw new NotFoundException(nameof(Unit), id);
        unit.Name = request.Name.Trim();
        unit.Symbol = request.Symbol.Trim();
        unit.AllowsDecimal = request.AllowsDecimal;
        await db.SaveChangesAsync(ct);
        return new UnitDto(unit.Id, unit.Name, unit.Symbol, unit.AllowsDecimal);
    }

    public async Task<IReadOnlyList<VehicleDto>> VehiclesAsync(string? search, CancellationToken ct)
    {
        var q = db.Vehicles.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(search))
        {
            var s = $"%{search.Trim()}%";
            q = q.Where(v => EF.Functions.ILike(v.Make, s) || EF.Functions.ILike(v.Model, s) || (v.EngineCode != null && EF.Functions.ILike(v.EngineCode, s)));
        }
        var list = await q.OrderBy(v => v.Make).ThenBy(v => v.Model).ThenBy(v => v.YearFrom).Take(500).ToListAsync(ct);
        return list.Select(ToDto).ToList();
    }

    public async Task<VehicleDto> SaveVehicleAsync(int? id, SaveVehicleRequest request, CancellationToken ct)
    {
        if (request.YearFrom > request.YearTo) throw new BusinessRuleException("'Year from' must be before 'Year to'.");
        var vehicle = id is null
            ? db.Vehicles.Add(new Vehicle { Make = request.Make, Model = request.Model }).Entity
            : await db.Vehicles.FindAsync([id.Value], ct) ?? throw new NotFoundException(nameof(Vehicle), id);
        vehicle.Make = request.Make.Trim();
        vehicle.Model = request.Model.Trim();
        vehicle.YearFrom = request.YearFrom;
        vehicle.YearTo = request.YearTo;
        vehicle.EngineCode = request.EngineCode;
        vehicle.FuelType = request.FuelType;
        await db.SaveChangesAsync(ct);
        return ToDto(vehicle);
    }

    public static VehicleDto ToDto(Vehicle v) =>
        new(v.Id, v.Make, v.Model, v.YearFrom, v.YearTo, v.EngineCode, v.FuelType, Label(v));

    public static string Label(Vehicle v)
    {
        var years = v.YearFrom is null ? "" : v.YearTo is null ? $" {v.YearFrom}+" : $" {v.YearFrom}–{v.YearTo}";
        var engine = string.IsNullOrEmpty(v.EngineCode) ? "" : $" ({v.EngineCode})";
        return $"{v.Make} {v.Model}{years}{engine}";
    }

    public async Task DeleteBrandAsync(int id, CancellationToken ct)
    {
        var brand = await db.Brands.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Brand), id);
        var used = await db.Products.CountAsync(p => p.BrandId == id, ct);
        if (used > 0) throw new BusinessRuleException($"{brand.Name} is used by {used} product(s). Change their brand first, or mark the brand inactive.", "in_use");
        db.Brands.Remove(brand);
        await SafeDelete.SaveAsync(db, $"{brand.Name} is still in use. Mark it inactive instead.", ct);
    }

    public async Task DeleteUnitAsync(int id, CancellationToken ct)
    {
        var unit = await db.Units.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Unit), id);
        if (id == 1) throw new BusinessRuleException($"{unit.Name} is the default unit and can't be deleted.", "in_use");
        var used = await db.Products.CountAsync(p => p.UnitId == id, ct);
        if (used > 0) throw new BusinessRuleException($"{unit.Name} is used by {used} product(s). Change their unit first.", "in_use");
        db.Units.Remove(unit);
        await SafeDelete.SaveAsync(db, $"{unit.Name} is still in use.", ct);
    }

    public async Task DeleteVehicleAsync(int id, CancellationToken ct)
    {
        var vehicle = await db.Vehicles.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Vehicle), id);
        var used = await db.ProductVehicles.CountAsync(v => v.VehicleId == id, ct);
        if (used > 0) throw new BusinessRuleException($"{vehicle.Make} {vehicle.Model} is listed as compatible on {used} product(s). Remove it from those products first.", "in_use");
        db.Vehicles.Remove(vehicle);
        await SafeDelete.SaveAsync(db, $"{vehicle.Make} {vehicle.Model} is still in use.", ct);
    }
}
