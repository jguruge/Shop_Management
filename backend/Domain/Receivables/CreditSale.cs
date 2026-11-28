namespace ShopManagement.Api.Domain;

// The unpaid part of a sale: a receivable on the customer's account
public class CreditSale : BaseEntity
{
    public int SaleId { get; set; }
    public Sale Sale { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public decimal CreditAmount { get; set; }
    public decimal PaidAmount { get; set; }
    // Returned goods taken off this credit
    public decimal ReturnCredit { get; set; }
    public decimal WrittenOffAmount { get; set; }
    // Always CreditAmount − PaidAmount − ReturnCredit − WrittenOffAmount
    public decimal Balance { get; set; }
    public DateOnly DueDate { get; set; }
    public CreditStatus Status { get; set; } = CreditStatus.Unpaid;
    public DateOnly? PromiseToPayDate { get; set; }
    public string? WriteOffReason { get; set; }
}

public class CustomerPayment : BaseEntity
{
    public required string ReceiptNo { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public DateTime PaymentDate { get; set; } = DateTime.UtcNow;
    public decimal Amount { get; set; }
    // Over-payment kept as customer advance; used on the next credit sale
    public decimal UnallocatedAmount { get; set; }
    public PaymentMethod Method { get; set; }
    public string? Reference { get; set; }
    public string? ChequeNo { get; set; }
    public DateOnly? ChequeDate { get; set; }
    public RecordStatus Status { get; set; } = RecordStatus.Active;
    public string? ReverseReason { get; set; }
    public ICollection<PaymentAllocation> Allocations { get; set; } = [];
}

public class PaymentAllocation
{
    public int Id { get; set; }
    public int CustomerPaymentId { get; set; }
    public CustomerPayment CustomerPayment { get; set; } = null!;
    public int CreditSaleId { get; set; }
    public CreditSale CreditSale { get; set; } = null!;
    public decimal Amount { get; set; }
}

public class FollowUpNote : BaseEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public required string Note { get; set; }
    public DateOnly? PromiseDate { get; set; }
}

public class ReminderLog : BaseEntity
{
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public ReminderChannel Channel { get; set; }
    public required string Message { get; set; }
    public required string Status { get; set; }
}
