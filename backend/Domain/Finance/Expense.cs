namespace ShopManagement.Api.Domain;

public class ExpenseType : BaseEntity
{
    public required string Name { get; set; }
    public bool IsActive { get; set; } = true;
}

public class Expense : BaseEntity
{
    public DateOnly ExpenseDate { get; set; }
    public int ExpenseTypeId { get; set; }
    public ExpenseType ExpenseType { get; set; } = null!;
    public decimal Amount { get; set; }
    public PaymentMethod Method { get; set; } = PaymentMethod.Cash;
    public string? PaidTo { get; set; }
    public string? Note { get; set; }
    public string? ReceiptStorageKey { get; set; }
    public int? CashSessionId { get; set; }
}

public class CashSession : BaseEntity
{
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public DateTime OpenedAt { get; set; } = DateTime.UtcNow;
    public decimal OpeningCash { get; set; }
    public DateTime? ClosedAt { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? Difference { get; set; }
    public string? Notes { get; set; }
    public ICollection<CashMovement> Movements { get; set; } = [];
}

public class CashMovement : BaseEntity
{
    public int CashSessionId { get; set; }
    public CashSession CashSession { get; set; } = null!;
    public CashMovementType Type { get; set; }
    public decimal Amount { get; set; }
    public required string Reason { get; set; }
}
