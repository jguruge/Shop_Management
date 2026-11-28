using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Documents.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Paging;
using ShopManagement.Api.Features.Shared.Storage;

namespace ShopManagement.Api.Features.Documents.Services;

// Documents section: upload any file with a name, list and search them, view or download them later
public class DocumentService(AppDbContext db, IFileStorage storage)
{
    public const long MaxBytes = 25 * 1024 * 1024;

    private static readonly FileExtensionContentTypeProvider Types = new();

    // Only these are shown inside the browser; anything else (HTML, SVG, Office files…) is always downloaded,
    // so an uploaded file can never run script in the app
    private static readonly HashSet<string> Previewable =
        ["application/pdf", "image/png", "image/jpeg", "image/gif", "image/webp", "image/bmp", "text/plain"];

    private static string KindOf(string contentType) =>
        contentType == "application/pdf" ? "Pdf" : contentType.StartsWith("image/") ? "Image" : "Other";

    private static DocumentDto ToDto(ShopDocument d, string? uploadedBy) =>
        new(d.Id, d.Name, d.Notes, d.DocumentCategoryId, d.DocumentCategory?.Name, d.FileName, d.ContentType, d.SizeBytes, KindOf(d.ContentType), Previewable.Contains(d.ContentType),
            d.CreatedAt, uploadedBy, d.UpdatedAt);

    public async Task<PagedResult<DocumentDto>> ListAsync(DocumentQuery query, CancellationToken ct)
    {
        var q = db.Documents.AsNoTracking().Include(d => d.DocumentCategory).AsQueryable();
        if (query.CategoryId is not null) q = q.Where(d => d.DocumentCategoryId == query.CategoryId);
        if (!string.IsNullOrWhiteSpace(query.Search))
            foreach (var word in query.Search.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            {
                var like = $"%{word}%";
                q = q.Where(d => EF.Functions.ILike(d.Name, like) || EF.Functions.ILike(d.FileName, like) || (d.Notes != null && EF.Functions.ILike(d.Notes, like)));
            }
        q = query.Kind switch
        {
            "Pdf" => q.Where(d => d.ContentType == "application/pdf"),
            "Image" => q.Where(d => d.ContentType.StartsWith("image/")),
            "Other" => q.Where(d => d.ContentType != "application/pdf" && !d.ContentType.StartsWith("image/")),
            _ => q,
        };
        var page = await q.OrderByDescending(d => d.CreatedAt)
            .Select(d => new { Doc = d, By = db.Users.Where(u => u.Id == d.CreatedById).Select(u => u.FullName).FirstOrDefault() })
            .ToPagedAsync(query, ct);
        return new PagedResult<DocumentDto>(page.Items.Select(x => ToDto(x.Doc, x.By)).ToList(), page.Total, page.Page, page.PageSize);
    }

    public async Task<DocumentDto> GetAsync(int id, CancellationToken ct)
    {
        var d = await db.Documents.AsNoTracking().Include(x => x.DocumentCategory).FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Document", id);
        return ToDto(d, await db.Users.Where(u => u.Id == d.CreatedById).Select(u => u.FullName).FirstOrDefaultAsync(ct));
    }

    public async Task<DocumentDto> UploadAsync(string? name, string? notes, int? categoryId, IFormFile? file, CancellationToken ct)
    {
        await RequireCategoryAsync(categoryId, ct);
        if (file is null || file.Length == 0) throw new BusinessRuleException("Choose the file to upload.");
        if (file.Length > MaxBytes) throw new BusinessRuleException("The file is larger than 25 MB.");
        var fileName = Path.GetFileName(file.FileName);
        if (string.IsNullOrWhiteSpace(fileName)) fileName = "document";
        if (fileName.Length > 200) fileName = fileName[^200..];
        var ext = Path.GetExtension(fileName).ToLowerInvariant();
        // Trust the extension, not what the browser claims
        var contentType = Types.TryGetContentType(fileName, out var t) ? t : "application/octet-stream";
        var title = string.IsNullOrWhiteSpace(name) ? Path.GetFileNameWithoutExtension(fileName) : name.Trim();
        if (title.Length > 150) throw new BusinessRuleException("The document name can be at most 150 characters.");

        await using var stream = file.OpenReadStream();
        var key = await storage.SaveAsync(stream, "documents", ext.Length is > 0 and <= 10 ? ext : ".bin", ct);
        var doc = new ShopDocument
        {
            Name = title, Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(), DocumentCategoryId = categoryId, FileName = fileName,
            ContentType = contentType, SizeBytes = file.Length, StorageKey = key
        };
        db.Documents.Add(doc);
        await db.SaveChangesAsync(ct);
        return await GetAsync(doc.Id, ct);
    }

    public async Task<DocumentDto> UpdateAsync(int id, UpdateDocumentRequest r, CancellationToken ct)
    {
        var d = await db.Documents.FindAsync([id], ct) ?? throw new NotFoundException("Document", id);
        if (string.IsNullOrWhiteSpace(r.Name)) throw new BusinessRuleException("Enter the document name.");
        await RequireCategoryAsync(r.CategoryId, ct);
        d.Name = r.Name.Trim();
        d.DocumentCategoryId = r.CategoryId;
        d.Notes = string.IsNullOrWhiteSpace(r.Notes) ? null : r.Notes.Trim();
        await db.SaveChangesAsync(ct);
        return await GetAsync(id, ct);
    }

    private async Task RequireCategoryAsync(int? categoryId, CancellationToken ct)
    {
        if (categoryId is null || !await db.DocumentCategories.AnyAsync(c => c.Id == categoryId, ct))
            throw new BusinessRuleException("Choose which category the document belongs to.");
    }

    // ---------- Categories ----------

    public async Task<IReadOnlyList<DocumentCategoryDto>> CategoriesAsync(CancellationToken ct) =>
        await db.DocumentCategories.AsNoTracking().OrderBy(c => c.DisplayOrder).ThenBy(c => c.Name)
            .Select(c => new DocumentCategoryDto(c.Id, c.Name, c.DisplayOrder, db.Documents.Count(d => d.DocumentCategoryId == c.Id)))
            .ToListAsync(ct);

    public async Task<DocumentCategoryDto> SaveCategoryAsync(int? id, SaveDocumentCategoryRequest r, CancellationToken ct)
    {
        var name = r.Name.Trim();
        if (name.Length == 0) throw new BusinessRuleException("Enter the category name.");
        if (await db.DocumentCategories.AnyAsync(c => c.Id != id && c.Name.ToLower() == name.ToLower(), ct))
            throw new BusinessRuleException($"There is already a category called \"{name}\".", "duplicate");
        var category = id is null
            ? db.DocumentCategories.Add(new DocumentCategory { Name = name, DisplayOrder = r.DisplayOrder == 0 ? await NextOrderAsync(ct) : r.DisplayOrder }).Entity
            : await db.DocumentCategories.FindAsync([id.Value], ct) ?? throw new NotFoundException("Document category", id);
        category.Name = name;
        if (id is not null) category.DisplayOrder = r.DisplayOrder;
        await db.SaveChangesAsync(ct);
        return new DocumentCategoryDto(category.Id, category.Name, category.DisplayOrder, await db.Documents.CountAsync(d => d.DocumentCategoryId == category.Id, ct));
    }

    private async Task<int> NextOrderAsync(CancellationToken ct) => (await db.DocumentCategories.MaxAsync(c => (int?)c.DisplayOrder, ct) ?? 0) + 10;

    public async Task DeleteCategoryAsync(int id, CancellationToken ct)
    {
        var category = await db.DocumentCategories.FindAsync([id], ct) ?? throw new NotFoundException("Document category", id);
        var count = await db.Documents.CountAsync(d => d.DocumentCategoryId == id, ct);
        if (count > 0) throw new BusinessRuleException($"{category.Name} still has {count} document(s). Move them to another category first.", "in_use");
        db.DocumentCategories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var d = await db.Documents.FindAsync([id], ct) ?? throw new NotFoundException("Document", id);
        db.Documents.Remove(d);
        await db.SaveChangesAsync(ct);
        // The stored file is left in place (storage has no delete); it is no longer reachable from the app
    }

    public async Task<(Stream Stream, string ContentType, string FileName, bool Inline)> OpenAsync(int id, CancellationToken ct)
    {
        var d = await db.Documents.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct) ?? throw new NotFoundException("Document", id);
        var stream = await storage.OpenAsync(d.StorageKey, ct) ?? throw new NotFoundException("Document file", id);
        var inline = Previewable.Contains(d.ContentType);
        return (stream, inline ? d.ContentType : "application/octet-stream", d.FileName, inline);
    }
}
