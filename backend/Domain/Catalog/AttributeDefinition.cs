namespace ShopManagement.Api.Domain;

public class AttributeDefinition : BaseEntity
{
    public int ProductTypeId { get; set; }
    public ProductType ProductType { get; set; } = null!;

    public required string Name { get; set; }
    public required string Code { get; set; }
    public AttributeDataType DataType { get; set; }
    public string? Unit { get; set; }
    public List<string> Options { get; set; } = [];

    public bool IsRequired { get; set; }
    public bool IsSearchable { get; set; }
    public bool ShowOnQr { get; set; } = true;
    public bool ShowOnLabel { get; set; }
    public int DisplayOrder { get; set; }
    public decimal? MinValue { get; set; }
    public decimal? MaxValue { get; set; }
    public string? Pattern { get; set; }
    public bool IsActive { get; set; } = true;
}
