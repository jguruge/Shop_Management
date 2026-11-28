namespace ShopManagement.Api.Domain;

public class Vehicle : BaseEntity
{
    public required string Make { get; set; }
    public required string Model { get; set; }
    public int? YearFrom { get; set; }
    public int? YearTo { get; set; }
    public string? EngineCode { get; set; }
    public string? FuelType { get; set; }
}
