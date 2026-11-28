using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Products.DTOs;
using ShopManagement.Api.Features.Products.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Products.Controllers;

[ApiController]
[Route("api/products")]
public class ProductsController(ProductService products, QrService qr) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<ProductListItem>> List([FromQuery] ProductQuery query, CancellationToken ct) => products.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<ProductDetail> Get(int id, CancellationToken ct) => products.GetAsync(id, ct);

    [HttpGet("lookup")]
    public async Task<ActionResult<ProductDetail>> Lookup([FromQuery] string code, CancellationToken ct)
    {
        var id = await products.LookupAsync(code, ct);
        return id is null ? NotFound(new { status = 404, detail = $"No product found for '{code}'." }) : await products.GetAsync(id.Value, ct);
    }

    [HttpGet("duplicates")]
    public Task<IReadOnlyList<DuplicateCandidate>> Duplicates([FromQuery] string? name, [FromQuery] string? partNumber,
        [FromQuery] int? brandId, [FromQuery] int? excludeId, CancellationToken ct) =>
        products.FindDuplicatesAsync(name, partNumber, brandId, excludeId, ct);

    [HttpPost, Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductDetail> Create(SaveProductRequest request, CancellationToken ct) => products.CreateAsync(RequireSupplier(request), ct);

    [HttpPut("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductDetail> Update(int id, SaveProductRequest request, CancellationToken ct) => products.UpdateAsync(id, RequireSupplier(request), ct);

    // Registering or editing a product in the form needs its supplier; CSV import and clone may leave it empty
    private static SaveProductRequest RequireSupplier(SaveProductRequest request) =>
        request.SupplierId is null ? throw new BusinessRuleException("Select the supplier for this product.", "supplier_required") : request;

    [HttpPost("{id:int}/clone"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductDetail> Clone(int id, CancellationToken ct) => products.CloneAsync(id, ct);

    [HttpPost("{id:int}/status/{status}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> SetStatus(int id, ProductStatus status, CancellationToken ct)
    {
        await products.SetStatusAsync(id, status, ct);
        return NoContent();
    }

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await products.DeleteAsync(id, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/price-history")]
    public Task<IReadOnlyList<PriceHistoryDto>> PriceHistory(int id, CancellationToken ct) => products.PriceHistoryAsync(id, ct);

    [HttpPost("bulk-price-update"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<object> BulkPriceUpdate(BulkPriceUpdateRequest request, CancellationToken ct) =>
        new { updated = await products.BulkPriceUpdateAsync(request, ct) };

    [HttpPost("{id:int}/photo"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> UploadPhoto(int id, IFormFile file, CancellationToken ct)
    {
        await products.SavePhotoAsync(id, file, ct);
        return NoContent();
    }

    [HttpGet("{id:int}/photo")]
    public async Task<IActionResult> Photo(int id, CancellationToken ct)
    {
        var photo = await products.OpenPhotoAsync(id, ct);
        return photo is null ? NotFound() : File(photo.Value.Stream, photo.Value.ContentType);
    }

    [HttpGet("{id:int}/qr.png")]
    public async Task<IActionResult> QrPng(int id, [FromQuery] int size = 10, CancellationToken ct = default) =>
        File(await qr.PngAsync(id, size, ct), "image/png");

    [HttpGet("{id:int}/qr.svg")]
    public async Task<IActionResult> QrSvg(int id, CancellationToken ct) =>
        Content(await qr.SvgAsync(id, ct), "image/svg+xml");

    [HttpPost("{id:int}/qr/regenerate"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<ProductDetail> RegenerateQr(int id, CancellationToken ct) => products.RegenerateQrAsync(id, ct);

    [HttpGet("export")]
    public async Task<IActionResult> Export([FromQuery] ProductQuery query, CancellationToken ct) =>
        File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(await products.ExportCsvAsync(query, ct))).ToArray(),
            "text/csv", $"products-{DateTime.Now:yyyyMMdd}.csv");

    [HttpPost("import"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    [RequestSizeLimit(5 * 1024 * 1024)]
    public async Task<ImportResult> Import(IFormFile file, [FromQuery] bool dryRun = true, CancellationToken ct = default)
    {
        await using var stream = file.OpenReadStream();
        return await products.ImportCsvAsync(stream, dryRun, ct);
    }
}

[ApiController]
[Route("api")]
public class QrController(QrService qr) : ControllerBase
{
    [HttpGet("qr/{code}")]
    public Task<QrScanResult> Scan(string code, CancellationToken ct) => qr.ScanAsync(code, ct);

    [HttpGet("public/qr/{code}"), AllowAnonymous, EnableRateLimiting("public")]
    public Task<PublicQrResult> Public(string code, CancellationToken ct) => qr.PublicAsync(code, ct);

    [HttpPost("labels")]
    public async Task<IActionResult> Labels(LabelRequest request, CancellationToken ct) =>
        File(await qr.LabelsPdfAsync(request, ct), "application/pdf", "labels.pdf");
}
