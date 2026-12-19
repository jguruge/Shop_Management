using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Sales.DTOs;

public record SaleItemInput(int? ProductId, decimal Quantity, decimal? UnitPrice, decimal Discount = 0, int? SellUnitId = null,
    [StringLength(200)] string? ManualName = null, [StringLength(30)] string? ManualUnit = null);

public record SalePaymentInput(PaymentMethod Method, decimal Amount, string? Reference = null, string? ChequeNo = null, DateOnly? ChequeDate = null);

public record CreateSaleRequest
{
    public int? CustomerId { get; init; }
    public string? VehicleNo { get; init; }
    public List<SaleItemInput> Items { get; init; } = [];
    public decimal BillDiscount { get; init; }
    public List<SalePaymentInput> Payments { get; init; } = [];
    public string? Notes { get; init; }
    // Give the goods free: prices become 0, a note (reason) is required and a Manager/Admin approves
    public bool FreeOfCharge { get; init; }
    // Manager/Admin PIN for prices below minimum, large discounts and credit overrides (FR-SL-03, FR-SL-12)
    public string? ApprovalPin { get; init; }
}

public class SaleQuery : PageQuery
{
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }
    public int? CustomerId { get; set; }
    public int? SellerId { get; set; }
    public SaleStatus? Status { get; set; }
    public bool? Credit { get; set; }
}

public record SaleListItem(int Id, string SaleNo, DateTime SaleDate, string? CustomerName, int? CustomerId, string Seller,
    decimal Total, decimal PaidAmount, decimal BalanceAmount, decimal ReturnedAmount, SaleStatus Status, int ItemCount, string PaymentMethods, bool IsFreeOfCharge);

public record SaleItemDto(int Id, int? ProductId, string ProductName, string Sku, string? UnitSymbol, string? UnitLabel, decimal Quantity, decimal UnitPrice,
    decimal Discount, decimal LineTotal, decimal ReturnedQuantity, decimal? UnitCost, string? ApprovedBy);

public record SalePaymentDto(PaymentMethod Method, decimal Amount, string? Reference, string? ChequeNo, DateOnly? ChequeDate);

public record SaleDetail(int Id, string SaleNo, DateTime SaleDate, int? CustomerId, string? CustomerName, string? CustomerMobile,
    int SellerId, string Seller, string? VehicleNo, decimal Subtotal, decimal Discount, decimal Total, decimal PaidAmount,
    decimal BalanceAmount, decimal ReturnedAmount, SaleStatus Status, string? Notes, string? VoidReason, DateOnly? DueDate, bool IsFreeOfCharge, string? ApprovedBy,
    decimal? CustomerOutstanding, decimal? GrossProfit, IReadOnlyList<SaleItemDto> Items, IReadOnlyList<SalePaymentDto> Payments);

public record VoidRequest([Required, StringLength(300)] string Reason);

public record ReturnItemInput(int SaleItemId, decimal Quantity, bool Restock = true);
public record ReturnRequest(List<ReturnItemInput> Items, [StringLength(300)] string? Reason);
public record ReturnResult(string ReturnNo, decimal Amount, decimal CreditedToAccount, decimal CashRefund, SaleDetail Sale);
