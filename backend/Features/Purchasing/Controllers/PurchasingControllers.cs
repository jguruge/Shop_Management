using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Purchasing.DTOs;
using ShopManagement.Api.Features.Purchasing.Ocr;
using ShopManagement.Api.Features.Purchasing.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Purchasing.Controllers;

[ApiController]
[Authorize(Roles = AppRoles.ManagerOrAdmin)]
[Route("api/suppliers")]
public class SuppliersController(SupplierService suppliers) : ControllerBase
{
    [HttpGet]
    public Task<IReadOnlyList<SupplierDto>> List([FromQuery] string? search, CancellationToken ct) => suppliers.ListAsync(search, ct);

    [HttpGet("{id:int}")]
    public Task<SupplierDto> Get(int id, CancellationToken ct) => suppliers.GetAsync(id, ct);

    [HttpPost]
    public Task<SupplierDto> Create(SaveSupplierRequest request, CancellationToken ct) => suppliers.SaveAsync(null, request, ct);

    [HttpPut("{id:int}")]
    public Task<SupplierDto> Update(int id, SaveSupplierRequest request, CancellationToken ct) => suppliers.SaveAsync(id, request, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await suppliers.DeleteAsync(id, ct); return NoContent(); }

    [HttpGet("{id:int}/payments")]
    public Task<IReadOnlyList<SupplierPaymentDto>> Payments(int id, CancellationToken ct) => suppliers.PaymentsAsync(id, ct);

    [HttpPost("{id:int}/payments")]
    public Task<SupplierDto> Pay(int id, SupplierPaymentRequest request, CancellationToken ct) => suppliers.RecordPaymentAsync(id, request, ct);
}

[ApiController]
[Authorize(Roles = AppRoles.ManagerOrAdmin)]
[Route("api/purchase-invoices")]
public class PurchaseInvoicesController(PurchaseInvoiceService invoices, InvoiceOcrService ocr) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PurchaseInvoiceListItem>> List([FromQuery] PurchaseInvoiceQuery query, CancellationToken ct) => invoices.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<PurchaseInvoiceDetail> Get(int id, CancellationToken ct) => invoices.GetAsync(id, ct);

    [HttpPost]
    public Task<PurchaseInvoiceDetail> Create(SavePurchaseInvoiceRequest request, CancellationToken ct) => invoices.SaveDraftAsync(null, request, ct);

    [HttpPut("{id:int}")]
    public Task<PurchaseInvoiceDetail> Update(int id, SavePurchaseInvoiceRequest request, CancellationToken ct) => invoices.SaveDraftAsync(id, request, ct);

    [HttpPost("{id:int}/post")]
    public Task<PostResult> Post(int id, CancellationToken ct) => invoices.PostAsync(id, ct);

    [HttpPost("{id:int}/unpost"), Authorize(Roles = AppRoles.Admin)]
    public Task<PurchaseInvoiceDetail> Unpost(int id, CancellationToken ct) => invoices.UnpostAsync(id, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct)
    {
        await invoices.DeleteDraftAsync(id, ct);
        return NoContent();
    }

    // FR-OCR-01: upload a photo/PDF; runOcr=false stores it for manual entry
    [HttpPost("documents")]
    [RequestSizeLimit(16 * 1024 * 1024)]
    public Task<UploadResult> Upload(IFormFile file, [FromQuery] bool runOcr = true, CancellationToken ct = default) =>
        ocr.UploadAsync(file, runOcr, ct);

    [HttpGet("documents/{id:int}/review")]
    public Task<OcrReview> Review(int id, CancellationToken ct) => ocr.ReviewAsync(id, ct);

    [HttpPost("documents/{id:int}/retry")]
    public async Task<IActionResult> Retry(int id, CancellationToken ct)
    {
        await ocr.RetryAsync(id, ct);
        return Accepted();
    }

    [HttpGet("documents/{id:int}/file")]
    public async Task<IActionResult> File(int id, CancellationToken ct)
    {
        var (stream, type, name) = await ocr.OpenFileAsync(id, ct);
        return File(stream, type, enableRangeProcessing: true);
    }
}

[ApiController]
[Authorize(Roles = AppRoles.ManagerOrAdmin)]
[Route("api/purchase-requests")]
public class PurchaseRequestsController(PurchaseRequestService requests) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<PurchaseRequestListItem>> List([FromQuery] PurchaseRequestQuery query, CancellationToken ct) => requests.ListAsync(query, ct);

    [HttpGet("{id:int}")]
    public Task<PurchaseRequestDetail> Get(int id, CancellationToken ct) => requests.GetAsync(id, ct);

    [HttpPost]
    public Task<PurchaseRequestDetail> Create(SavePurchaseRequest request, CancellationToken ct) => requests.CreateAsync(request, ct);

    [HttpPut("{id:int}")]
    public Task<PurchaseRequestDetail> Update(int id, SavePurchaseRequest request, CancellationToken ct) => requests.UpdateAsync(id, request, ct);

    [HttpPost("{id:int}/sent")]
    public Task<PurchaseRequestDetail> MarkSent(int id, CancellationToken ct) => requests.SetStatusAsync(id, PurchaseRequestStatus.Sent, ct);

    [HttpPost("{id:int}/cancel")]
    public Task<PurchaseRequestDetail> Cancel(int id, CancellationToken ct) => requests.SetStatusAsync(id, PurchaseRequestStatus.Cancelled, ct);

    [HttpDelete("{id:int}")]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await requests.DeleteAsync(id, ct); return NoContent(); }

    [HttpGet("{id:int}/pdf")]
    public async Task<IActionResult> Pdf(int id, CancellationToken ct)
    {
        var (pdf, name) = await requests.PdfAsync(id, ct);
        return File(pdf, "application/pdf", name);
    }
}
