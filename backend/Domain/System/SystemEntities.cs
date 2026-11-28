namespace ShopManagement.Api.Domain;

public class Setting
{
    public int Id { get; set; }
    public required string Key { get; set; }
    public required string Value { get; set; }
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
}

public class AuditLogEntry
{
    public long Id { get; set; }
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public required string Action { get; set; }
    public required string EntityType { get; set; }
    public string? EntityId { get; set; }
    public string? ChangesJson { get; set; }
    public DateTime OccurredAt { get; set; } = DateTime.UtcNow;
}

public class NumberSequence
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public int Year { get; set; }
    public long NextValue { get; set; }
}
