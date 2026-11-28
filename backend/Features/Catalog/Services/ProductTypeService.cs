using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Catalog.DTOs;
using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Catalog.Services;

public partial class ProductTypeService(AppDbContext db)
{
    public async Task<IReadOnlyList<ProductTypeDto>> ListAsync(bool includeInactive, CancellationToken ct)
    {
        var types = await db.ProductTypes.AsNoTracking()
            .Include(t => t.Category).Include(t => t.Attributes)
            .Where(t => includeInactive || t.IsActive)
            .OrderBy(t => t.Name).ToListAsync(ct);
        var counts = await db.Products.Where(p => p.ProductTypeId != null)
            .GroupBy(p => p.ProductTypeId!.Value).ToDictionaryAsync(g => g.Key, g => g.Count(), ct);
        return types.Select(t => ToDto(t, counts.GetValueOrDefault(t.Id))).ToList();
    }

    public async Task<ProductTypeDto> GetAsync(int id, CancellationToken ct)
    {
        var type = await db.ProductTypes.AsNoTracking().Include(t => t.Category).Include(t => t.Attributes)
            .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Product type", id);
        return ToDto(type, await db.Products.CountAsync(p => p.ProductTypeId == id, ct));
    }

    public async Task<ProductTypeDto> SaveAsync(int? id, SaveProductTypeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Product type name is required.");
        if (!await db.Categories.AnyAsync(c => c.Id == request.CategoryId, ct))
            throw new BusinessRuleException("Category not found.");

        var type = id is null
            ? db.ProductTypes.Add(new ProductType { Name = request.Name }).Entity
            : await db.ProductTypes.FindAsync([id.Value], ct) ?? throw new NotFoundException("Product type", id);

        type.Name = request.Name.Trim();
        type.Description = request.Description;
        type.CategoryId = request.CategoryId;
        type.TracksExpiry = request.TracksExpiry;
        type.HasWarranty = request.HasWarranty;
        type.HasVehicleCompatibility = request.HasVehicleCompatibility;
        type.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return await GetAsync(type.Id, ct);
    }

    // FR-PC-13: copy a type with its attributes
    public async Task<ProductTypeDto> CloneAsync(int id, CancellationToken ct)
    {
        var source = await db.ProductTypes.AsNoTracking().Include(t => t.Attributes)
            .FirstOrDefaultAsync(t => t.Id == id, ct) ?? throw new NotFoundException("Product type", id);
        var name = $"{source.Name} (copy)";
        for (var i = 2; await db.ProductTypes.AnyAsync(t => t.Name == name, ct); i++) name = $"{source.Name} (copy {i})";

        var copy = new ProductType
        {
            Name = name, Description = source.Description, CategoryId = source.CategoryId,
            TracksExpiry = source.TracksExpiry, HasWarranty = source.HasWarranty,
            HasVehicleCompatibility = source.HasVehicleCompatibility,
            Attributes = source.Attributes.Select(a => new AttributeDefinition
            {
                Name = a.Name, Code = a.Code, DataType = a.DataType, Unit = a.Unit, Options = [.. a.Options],
                IsRequired = a.IsRequired, IsSearchable = a.IsSearchable, ShowOnQr = a.ShowOnQr, ShowOnLabel = a.ShowOnLabel,
                DisplayOrder = a.DisplayOrder, MinValue = a.MinValue, MaxValue = a.MaxValue, Pattern = a.Pattern, IsActive = a.IsActive
            }).ToList()
        };
        db.ProductTypes.Add(copy);
        await db.SaveChangesAsync(ct);
        return await GetAsync(copy.Id, ct);
    }

    public async Task<AttributeDto> SaveAttributeAsync(int typeId, int? attributeId, SaveAttributeRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Name)) throw new BusinessRuleException("Attribute name is required.");
        if (!await db.ProductTypes.AnyAsync(t => t.Id == typeId, ct)) throw new NotFoundException("Product type", typeId);

        var options = (request.Options ?? []).Select(o => o.Trim()).Where(o => o.Length > 0).Distinct().ToList();
        if (request.DataType is AttributeDataType.Select or AttributeDataType.MultiSelect && options.Count == 0)
            throw new BusinessRuleException("Select attributes need at least one option.");
        if (request.Pattern is not null)
        {
            try { _ = new Regex(request.Pattern); }
            catch (ArgumentException) { throw new BusinessRuleException("Validation pattern is not a valid regular expression."); }
        }

        AttributeDefinition attribute;
        if (attributeId is null)
        {
            var order = await db.AttributeDefinitions.Where(a => a.ProductTypeId == typeId)
                .Select(a => (int?)a.DisplayOrder).MaxAsync(ct) ?? 0;
            attribute = db.AttributeDefinitions.Add(new AttributeDefinition
            {
                ProductTypeId = typeId, Name = request.Name, Code = "", DisplayOrder = order + 1
            }).Entity;
        }
        else
        {
            attribute = await db.AttributeDefinitions.FirstOrDefaultAsync(a => a.Id == attributeId && a.ProductTypeId == typeId, ct)
                        ?? throw new NotFoundException("Attribute", attributeId);
            if (attribute.DataType != request.DataType &&
                await db.ProductAttributeValues.AnyAsync(v => v.AttributeDefinitionId == attribute.Id, ct))
                throw new BusinessRuleException("Products already use this attribute; its data type cannot change.");
        }

        attribute.Name = request.Name.Trim();
        attribute.Code = string.IsNullOrWhiteSpace(request.Code) ? ToCode(request.Name) : ToCode(request.Code);
        attribute.DataType = request.DataType;
        attribute.Unit = request.Unit;
        // FR-PC-22: removed options stay readable on old products because values are stored as text
        attribute.Options = options;
        attribute.IsRequired = request.IsRequired;
        attribute.IsSearchable = request.IsSearchable;
        attribute.ShowOnQr = request.ShowOnQr;
        attribute.ShowOnLabel = request.ShowOnLabel;
        attribute.MinValue = request.MinValue;
        attribute.MaxValue = request.MaxValue;
        attribute.Pattern = request.Pattern;
        attribute.IsActive = request.IsActive;
        await db.SaveChangesAsync(ct);
        return ToDto(attribute);
    }

    public async Task DeleteAttributeAsync(int typeId, int attributeId, CancellationToken ct)
    {
        var attribute = await db.AttributeDefinitions.FirstOrDefaultAsync(a => a.Id == attributeId && a.ProductTypeId == typeId, ct)
                        ?? throw new NotFoundException("Attribute", attributeId);
        if (await db.ProductAttributeValues.AnyAsync(v => v.AttributeDefinitionId == attributeId, ct))
        {
            attribute.IsActive = false; // keep values on existing products
        }
        else db.AttributeDefinitions.Remove(attribute);
        await db.SaveChangesAsync(ct);
    }

    public async Task ReorderAsync(int typeId, IReadOnlyList<int> attributeIds, CancellationToken ct)
    {
        var attributes = await db.AttributeDefinitions.Where(a => a.ProductTypeId == typeId).ToListAsync(ct);
        for (var i = 0; i < attributeIds.Count; i++)
        {
            var attribute = attributes.FirstOrDefault(a => a.Id == attributeIds[i]);
            if (attribute is not null) attribute.DisplayOrder = i + 1;
        }
        await db.SaveChangesAsync(ct);
    }

    public async Task DeleteAsync(int id, CancellationToken ct)
    {
        var type = await db.ProductTypes.FindAsync([id], ct) ?? throw new NotFoundException("Product type", id);
        if (await db.Products.AnyAsync(p => p.ProductTypeId == id, ct))
            throw new BusinessRuleException("Products use this type. Deactivate it instead.");
        db.ProductTypes.Remove(type);
        await db.SaveChangesAsync(ct);
    }

    private static string ToCode(string value) =>
        NonWord().Replace(value.Trim().ToLowerInvariant(), "_").Trim('_');

    [GeneratedRegex("[^a-z0-9]+")]
    private static partial Regex NonWord();

    public static AttributeDto ToDto(AttributeDefinition a) =>
        new(a.Id, a.Name, a.Code, a.DataType, a.Unit, a.Options, a.IsRequired, a.IsSearchable, a.ShowOnQr, a.ShowOnLabel,
            a.DisplayOrder, a.MinValue, a.MaxValue, a.Pattern, a.IsActive);

    private static ProductTypeDto ToDto(ProductType t, int productCount) =>
        new(t.Id, t.Name, t.Description, t.CategoryId, t.Category.Name, t.TracksExpiry, t.HasWarranty,
            t.HasVehicleCompatibility, t.IsActive, productCount,
            t.Attributes.OrderBy(a => a.DisplayOrder).Select(ToDto).ToList());
}
