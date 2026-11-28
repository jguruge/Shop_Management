using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Expenses.DTOs;

public record ExpenseTypeDto(int Id, string Name, bool IsActive);
public record SaveExpenseTypeRequest([Required, StringLength(60)] string Name, bool IsActive = true);

public class ExpenseQuery : PageQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? ExpenseTypeId { get; set; }
}

public record ExpenseDto(int Id, DateOnly ExpenseDate, int ExpenseTypeId, string ExpenseType, decimal Amount, PaymentMethod Method,
    string? PaidTo, string? Note, bool HasReceipt, string? CreatedBy, DateTime CreatedAt);

public record SaveExpenseRequest(DateOnly? ExpenseDate, [Range(1, int.MaxValue)] int ExpenseTypeId, [Range(0.01, double.MaxValue)] decimal Amount,
    PaymentMethod Method = PaymentMethod.Cash, string? PaidTo = null, string? Note = null);

public record OpenSessionRequest([Range(0, double.MaxValue)] decimal OpeningCash, string? Notes);
public record CashMovementRequest(CashMovementType Type, [Range(0.01, double.MaxValue)] decimal Amount, [Required, StringLength(200)] string Reason);
public record CloseSessionRequest([Range(0, double.MaxValue)] decimal CountedCash, string? Notes, Dictionary<int, int>? Denominations);

public record CashMovementDto(int Id, CashMovementType Type, decimal Amount, string Reason, DateTime CreatedAt);

public record CashSessionDto(int Id, int UserId, string UserName, DateTime OpenedAt, decimal OpeningCash, DateTime? ClosedAt,
    decimal CashSales, decimal CashCollections, decimal CashExpenses, decimal CashIn, decimal CashOut, decimal ExpectedCash,
    decimal? CountedCash, decimal? Difference, string? Notes, IReadOnlyList<CashMovementDto> Movements);
