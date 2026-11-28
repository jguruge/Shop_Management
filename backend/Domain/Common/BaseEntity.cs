namespace ShopManagement.Api.Domain;

public abstract class BaseEntity
{
    public int Id { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Set by AuditSaveChangesInterceptor from the signed-in user
    public int? CreatedById { get; set; }
    public int? UpdatedById { get; set; }
}
