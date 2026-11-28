using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using ShopManagement.Api.Features.Documents.DTOs;
using ShopManagement.Api.Features.Documents.Services;
using ShopManagement.Api.Features.Shared.Auth;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Documents.Controllers;

// Everyone signed in can find and view documents; managers and admins add, rename and delete them
[ApiController]
[Authorize]
[Route("api/documents")]
public class DocumentsController(DocumentService documents) : ControllerBase
{
    [HttpGet]
    public Task<PagedResult<DocumentDto>> List([FromQuery] DocumentQuery query, CancellationToken ct) => documents.ListAsync(query, ct);

    [HttpGet("categories")]
    public Task<IReadOnlyList<DocumentCategoryDto>> Categories(CancellationToken ct) => documents.CategoriesAsync(ct);

    [HttpPost("categories"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<DocumentCategoryDto> CreateCategory(SaveDocumentCategoryRequest request, CancellationToken ct) => documents.SaveCategoryAsync(null, request, ct);

    [HttpPut("categories/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<DocumentCategoryDto> UpdateCategory(int id, SaveDocumentCategoryRequest request, CancellationToken ct) => documents.SaveCategoryAsync(id, request, ct);

    [HttpDelete("categories/{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> DeleteCategory(int id, CancellationToken ct) { await documents.DeleteCategoryAsync(id, ct); return NoContent(); }

    [HttpGet("{id:int}")]
    public Task<DocumentDto> Get(int id, CancellationToken ct) => documents.GetAsync(id, ct);

    [HttpPost, Authorize(Roles = AppRoles.ManagerOrAdmin)]
    [RequestSizeLimit(DocumentService.MaxBytes + 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = DocumentService.MaxBytes + 1024 * 1024)]
    public Task<DocumentDto> Upload([FromForm] string? name, [FromForm] string? notes, [FromForm] int? categoryId, IFormFile? file, CancellationToken ct) =>
        documents.UploadAsync(name, notes, categoryId, file, ct);

    [HttpPut("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public Task<DocumentDto> Update(int id, UpdateDocumentRequest request, CancellationToken ct) => documents.UpdateAsync(id, request, ct);

    [HttpDelete("{id:int}"), Authorize(Roles = AppRoles.ManagerOrAdmin)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) { await documents.DeleteAsync(id, ct); return NoContent(); }

    // download=true always saves the file; otherwise PDFs, images and text open in the browser
    [HttpGet("{id:int}/file")]
    public async Task<IActionResult> File(int id, [FromQuery] bool download, CancellationToken ct)
    {
        var (stream, type, name, inline) = await documents.OpenAsync(id, ct);
        Response.Headers[HeaderNames.XContentTypeOptions] = "nosniff";
        if (inline && !download)
        {
            var disposition = new ContentDispositionHeaderValue("inline");
            disposition.SetHttpFileName(name);
            Response.Headers[HeaderNames.ContentDisposition] = disposition.ToString();
            return File(stream, type, enableRangeProcessing: true);
        }
        return File(stream, "application/octet-stream", name, enableRangeProcessing: true);
    }
}
