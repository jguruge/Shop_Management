using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Domain.Entities;
using ShopManagement.Infrastructure.Persistence;

namespace ShopManagement.Api.Controllers;

public record SupplierDto(int Id, string Name, string? Phone, string? Email, string? Address);
public record CreateSupplierRequest(string Name, string? Phone, string? Email, string? Address);

[ApiController]
[Route("api/[controller]")]
public class SuppliersController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SupplierDto>>> GetAll(CancellationToken ct) =>
        Ok(await db.Suppliers.AsNoTracking().OrderBy(s => s.Name)
            .Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Email, s.Address)).ToListAsync(ct));

    [HttpGet("{id:int}")]
    public async Task<ActionResult<SupplierDto>> GetById(int id, CancellationToken ct)
    {
        var supplier = await db.Suppliers.AsNoTracking().Where(s => s.Id == id)
            .Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Email, s.Address)).FirstOrDefaultAsync(ct);
        return supplier is null ? NotFound() : Ok(supplier);
    }

    [HttpPost]
    public async Task<ActionResult<SupplierDto>> Create(CreateSupplierRequest request, CancellationToken ct)
    {
        var name = request.Name.Trim();
        var existing = await db.Suppliers.AsNoTracking().Where(s => s.Name.ToLower() == name.ToLower())
            .Select(s => new SupplierDto(s.Id, s.Name, s.Phone, s.Email, s.Address)).FirstOrDefaultAsync(ct);
        if (existing is not null) return Ok(existing);

        var supplier = new Supplier { Name = name, Phone = request.Phone?.Trim(),
            Email = request.Email?.Trim(), Address = request.Address?.Trim() };
        db.Suppliers.Add(supplier);
        await db.SaveChangesAsync(ct);
        var result = new SupplierDto(supplier.Id, supplier.Name, supplier.Phone, supplier.Email, supplier.Address);
        return CreatedAtAction(nameof(GetById), new { id = supplier.Id }, result);
    }
}
