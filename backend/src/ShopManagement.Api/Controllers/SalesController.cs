using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Domain.Entities;
using ShopManagement.Infrastructure.Persistence;

namespace ShopManagement.Api.Controllers;

public record SaleFinderRow(int Id, DateTime CreatedAt, string? CustomerName, string PaymentMethod,
    decimal TotalAmount, int ItemCount);

[ApiController]
[Route("api/[controller]")]
public class SalesController(AppDbContext db) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<SaleFinderRow>>> Find(
        [FromQuery] DateTime? from, [FromQuery] DateTime? to, [FromQuery] string? search,
        [FromQuery] string? paymentMethod, CancellationToken ct)
    {
        var query = db.Sales.AsNoTracking().AsQueryable();
        if (from.HasValue) query = query.Where(s => s.CreatedAt >= from.Value);
        if (to.HasValue) query = query.Where(s => s.CreatedAt < to.Value.Date.AddDays(1));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = int.TryParse(term, out var saleId)
                ? query.Where(s => s.Id == saleId || (s.Customer != null && s.Customer.Name.Contains(term)))
                : query.Where(s => s.Customer != null && s.Customer.Name.Contains(term));
        }
        if (Enum.TryParse<ShopManagement.Domain.Enums.PaymentMethod>(paymentMethod, true, out var method))
            query = query.Where(s => s.PaymentMethod == method);

        return Ok(await query.OrderByDescending(s => s.CreatedAt)
            .Select(s => new SaleFinderRow(s.Id, s.CreatedAt, s.Customer == null ? null : s.Customer.Name,
                s.PaymentMethod.ToString(), s.TotalAmount, s.Items.Count)).ToListAsync(ct));
    }
}
