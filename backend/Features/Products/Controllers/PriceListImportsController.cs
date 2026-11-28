using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Features.Products.PriceLists;
using ShopManagement.Api.Features.Shared.Auth;

namespace ShopManagement.Api.Features.Products.Controllers;

// Upload a newer filter price list (PDF); it is read in the background, reviewed, then applied
[ApiController]
[Authorize(Roles = AppRoles.ManagerOrAdmin)]
[Route("api/filter-catalog/imports")]
public class PriceListImportsController(PriceListImportService imports) : ControllerBase
{
    [HttpGet("reader")]
    public PriceListAgentInfo Reader() => imports.Info();

    [HttpGet]
    public Task<IReadOnlyList<PriceListImportItem>> List(CancellationToken ct) => imports.ListAsync(ct);

    // reader = auto (AI agent when set up, else built-in) | agent | builtin
    [HttpPost]
    [RequestSizeLimit(21 * 1024 * 1024)]
    public Task<PriceListImportItem> Upload(IFormFile file, [FromQuery] string brand = "Sakura", [FromQuery] string reader = "auto", CancellationToken ct = default) =>
        imports.UploadAsync(file, brand, reader, ct);

    [HttpGet("{id:int}")]
    public Task<PriceListReview> Review(int id, CancellationToken ct) => imports.ReviewAsync(id, ct);

    [HttpPost("{id:int}/apply")]
    public Task<PriceListImportItem> Apply(int id, ApplyPriceListRequest request, CancellationToken ct) => imports.ApplyAsync(id, request, ct);

    [HttpPost("{id:int}/retry")]
    public async Task<IActionResult> Retry(int id, CancellationToken ct) { await imports.RetryAsync(id, ct); return Accepted(); }

    [HttpPost("{id:int}/discard")]
    public async Task<IActionResult> Discard(int id, CancellationToken ct) { await imports.DiscardAsync(id, ct); return NoContent(); }
}
