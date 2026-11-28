using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Receivables.DTOs;

public class CreditQuery : PageQuery
{
    public int? CustomerId { get; set; }
    // Unpaid | PartiallyPaid | Paid | Overdue | WrittenOff | Open (unpaid + partially paid)
    public string? Status { get; set; }
    public int? SellerId { get; set; }
}

public record CreditSaleDto(int Id, int SaleId, string SaleNo, DateTime SaleDate, int CustomerId, string CustomerName, string Mobile,
    decimal CreditAmount, decimal PaidAmount, decimal ReturnCredit, decimal WrittenOffAmount, decimal Balance, DateOnly DueDate,
    string Status, int DaysOverdue, DateOnly? PromiseToPayDate, string Seller, string Items);

public record AllocationInput(int CreditSaleId, [Range(0.01, double.MaxValue)] decimal Amount);

public record PaymentRequest
{
    [Range(0.01, double.MaxValue)] public decimal Amount { get; init; }
    public PaymentMethod Method { get; init; } = PaymentMethod.Cash;
    public string? Reference { get; init; }
    public string? ChequeNo { get; init; }
    public DateOnly? ChequeDate { get; init; }
    // Empty = oldest unpaid first (FR-CR-11)
    public List<AllocationInput> Allocations { get; init; } = [];
}

public record AllocationDto(int CreditSaleId, string SaleNo, decimal Amount);

public record PaymentDto(int Id, string ReceiptNo, int CustomerId, string CustomerName, DateTime PaymentDate, decimal Amount,
    decimal UnallocatedAmount, PaymentMethod Method, string? Reference, string? ChequeNo, DateOnly? ChequeDate,
    RecordStatus Status, string? ReverseReason, string? ReceivedBy, IReadOnlyList<AllocationDto> Allocations, decimal BalanceAfter);

public record ReverseRequest([Required, StringLength(300)] string Reason);
public record WriteOffRequest([Required, StringLength(300)] string Reason);
public record PromiseRequest(DateOnly? PromiseToPayDate);

public record AgingRow(int CustomerId, string Name, string Mobile, decimal Current, decimal Days1To7, decimal Days8To30,
    decimal Days31To60, decimal Days61To90, decimal Over90, decimal Total);

public record AgingReport(IReadOnlyList<AgingRow> Rows, AgingRow Totals);

public record CollectionItem(int CustomerId, string Name, string Mobile, CustomerType Type, decimal Outstanding, decimal Overdue,
    DateOnly OldestUnpaidDate, int DaysOverdue, DateTime? LastPaymentDate, DateOnly? PromiseDate, string? LastNote, int UnpaidInvoices);

// Result of the credit check shown at POS (FR-CR-30/31)
public record CreditCheck(bool CreditAllowed, decimal CreditLimit, decimal Outstanding, decimal Overdue, int MaxDaysOverdue,
    decimal Advance, decimal AvailableCredit, bool Blocked, string? BlockReason);
