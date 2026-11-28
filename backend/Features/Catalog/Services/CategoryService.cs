using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Catalog.Services;

public class CategoryService(AppDbContext db)
{
    public async Task<IReadOnlyList<CategoryDto>> TreeAsync(bool includeInactive, CancellationToken ct)
    {
        var rows = await db.Categories.AsNoTracking()
            .Where(c => includeInactive || c.IsActive)
            .Select(c => new { c.Id, c.Name, c.Description, c.ParentId, c.DisplayOrder, c.IsActive, Count = c.Products.Count })
            .ToListAsync(ct);

        return rows.OrderBy(r => r.DisplayOrder).ThenBy(r => r.Name)
            .Select(r => new CategoryDto(r.Id, r.Name, r.Description, null, r.DisplayOrder, r.IsActive, r.Count, []))
            .ToList();
    }

    public async Task<int> SaveAsync(int? id, SaveCategoryRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Category name is required.");

        var category = id is null
            ? db.Categories.Add(new Category { Name = request.Name }).Entity
            : await db.Categories.FindAsync([id.Value], ct) ?? throw new NotFoundException(nameof(Category), id);

        category.Name = request.Name.Trim();
        category.Description = request.Description;
        category.ParentId = null;
        category.DisplayOrder = request.DisplayOrder;
        category.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return category.Id;
    }

    // FR-PC-03: only empty categories can be deleted
    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var category = await db.Categories.FindAsync([id], ct) ?? throw new NotFoundException(nameof(Category), id);
        if (await db.Products.AnyAsync(p => p.CategoryId == id, ct) ||
            await db.ProductTypes.AnyAsync(t => t.CategoryId == id, ct))
            throw new BusinessRuleException("This category is in use. Deactivate it instead.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(ct);
    }

}
