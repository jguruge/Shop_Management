using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Documents.DTOs;

// Kind groups files for filtering and for how they open: Pdf and Image preview in the app, Other downloads
public record DocumentDto(int Id, string Name, string? Notes, int? CategoryId, string? CategoryName, string FileName, string ContentType, long SizeBytes, string Kind,
    bool CanPreview, DateTime CreatedAt, string? UploadedBy, DateTime? UpdatedAt);

public class DocumentQuery : PageQuery
{
    // "Pdf", "Image" or "Other"
    public string? Kind { get; set; }
    public int? CategoryId { get; set; }
}

public record UpdateDocumentRequest([Required, StringLength(150)] string Name, [StringLength(1000)] string? Notes, [Range(1, int.MaxValue)] int CategoryId);

public record DocumentCategoryDto(int Id, string Name, int DisplayOrder, int DocumentCount);
public record SaveDocumentCategoryRequest([Required, StringLength(80)] string Name, int DisplayOrder = 0);
