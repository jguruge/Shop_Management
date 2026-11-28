namespace ShopManagement.Api.Domain;

public class Unit : BaseEntity
{
    public required string Name { get; set; }
    public required string Symbol { get; set; }
    public bool AllowsDecimal { get; set; }
}
