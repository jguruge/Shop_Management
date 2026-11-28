namespace ShopManagement.Api.Domain;

// A file the shop keeps (licence, agreement, warranty card, price list, photo…): a name, an optional note and the file itself
public class ShopDocument : BaseEntity
{
    public required string Name { get; set; }
    public string? Notes { get; set; }
    public int? DocumentCategoryId { get; set; }
    public DocumentCategory? DocumentCategory { get; set; }
    public required string FileName { get; set; }
    public required string ContentType { get; set; }
    public long SizeBytes { get; set; }
    public required string StorageKey { get; set; }
}

// Groups documents (Business & licences, Agreements, Price lists…); the shop can add its own
public class DocumentCategory : BaseEntity
{
    public required string Name { get; set; }
    public int DisplayOrder { get; set; }
}
