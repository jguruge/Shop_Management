using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Inventory.DTOs;

public record StockMovementDto(int Id, int ProductId, string ProductName, string Sku, StockMovementType Type,
    decimal Quantity, decimal? UnitCost, decimal BalanceAfter, AdjustmentReason? Reason, string? ReferenceType,
    int? ReferenceId, string? ReferenceNo, string? Note, DateTime OccurredAt, string? CreatedBy);

public record AdjustmentRequest([Range(1, int.MaxValue)] int ProductId, decimal Quantity, AdjustmentReason Reason, string? Note);

public record ReorderSuggestion(int ProductId, string Sku, string Name, string? Brand, decimal Stock, decimal ReorderLevel,
    decimal SuggestedQty, string? LastSupplier, decimal? LastCost, DateOnly? LastPurchaseDate);

public record ValuationRow(string Group, int Products, decimal Quantity, decimal CostValue, decimal SellingValue);

public class MovementQuery : PageQuery
{
    public int? ProductId { get; set; }
    public StockMovementType? Type { get; set; }
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
}
