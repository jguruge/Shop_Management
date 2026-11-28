using System.ComponentModel.DataAnnotations;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Paging;

namespace ShopManagement.Api.Features.Customers.DTOs;

public class CustomerQuery : PageQuery
{
    public CustomerType? Type { get; set; }
    public CustomerStatus? Status { get; set; }
    public bool? WithBalance { get; set; }
    public bool? Overdue { get; set; }
}

public record CustomerListItem(int Id, string Code, string Name, CustomerType Type, string Mobile, string? City,
    bool CreditAllowed, decimal CreditLimit, decimal Outstanding, decimal Overdue, CustomerStatus Status, IReadOnlyList<string> Vehicles);

public record CustomerVehicleDto(int? Id, [Required, StringLength(20)] string VehicleNo, string? Make, string? Model, int? Year);

public record SaveCustomerRequest
{
    [Required, StringLength(150)] public string Name { get; init; } = "";
    public CustomerType Type { get; init; } = CustomerType.Regular;
    [Required, StringLength(20)] public string Mobile { get; init; } = "";
    public string? Phone2 { get; init; }
    public string? NicOrBrn { get; init; }
    public string? Address { get; init; }
    public string? City { get; init; }
    [EmailAddress] public string? Email { get; init; }
    public bool CreditAllowed { get; init; }
    public decimal CreditLimit { get; init; }
    public int? CreditPeriodDays { get; init; }
    public PriceLevel PriceLevel { get; init; } = PriceLevel.Retail;
    public string? GuarantorName { get; init; }
    public string? GuarantorPhone { get; init; }
    public string? Notes { get; init; }
    public CustomerStatus Status { get; init; } = CustomerStatus.Active;
    public List<CustomerVehicleDto> Vehicles { get; init; } = [];
}

public record AccountSummary(decimal TotalPurchases, decimal TotalPaid, decimal Outstanding, decimal Overdue, decimal Advance,
    decimal CreditLimit, decimal AvailableCredit, DateOnly? OldestUnpaidDate, int OverdueDays, DateTime? LastPaymentDate,
    int UnpaidInvoices);

public record CustomerDetail(int Id, string Code, string Name, CustomerType Type, string Mobile, string? Phone2, string? NicOrBrn,
    string? Address, string? City, string? Email, bool CreditAllowed, decimal CreditLimit, int CreditPeriodDays, PriceLevel PriceLevel,
    string? GuarantorName, string? GuarantorPhone, string? Notes, CustomerStatus Status, IReadOnlyList<CustomerVehicleDto> Vehicles,
    AccountSummary Account, DateTime CreatedAt);

public record StatementLine(DateTime Date, string Type, string Reference, string? Description, decimal Debit, decimal Credit, decimal Balance);

public record Statement(int CustomerId, string CustomerName, string Mobile, DateOnly From, DateOnly To, decimal OpeningBalance,
    IReadOnlyList<StatementLine> Lines, decimal ClosingBalance);

public record PurchaseHistoryItem(int SaleId, string SaleNo, DateTime Date, string? VehicleNo, decimal Total, decimal Balance,
    SaleStatus Status, string Items);

public record NoteDto(int Id, string Note, DateOnly? PromiseDate, DateTime CreatedAt, string? CreatedBy);
public record AddNoteRequest([Required, StringLength(500)] string Note, DateOnly? PromiseDate);

public record ReminderDto(int Id, ReminderChannel Channel, string Message, string Status, DateTime SentAt, string? SentBy);
public record SendReminderRequest(ReminderChannel Channel = ReminderChannel.Sms, string Language = "en", string? Message = null);
