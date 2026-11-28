namespace ShopManagement.Api.Domain;

public class Notification
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public User User { get; set; } = null!;
    public required string Type { get; set; }
    public required string Title { get; set; }
    public string? Body { get; set; }
    public string? Link { get; set; }
    public bool IsRead { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}

public class WeeklyUnpaidAlert
{
    public int Id { get; set; }
    public DateOnly WeekEnding { get; set; }
    public int CustomerCount { get; set; }
    public decimal TotalOutstanding { get; set; }
    public decimal TotalOverdue { get; set; }
    public DateTime GeneratedAt { get; set; } = DateTime.UtcNow;
    public ICollection<WeeklyUnpaidAlertLine> Lines { get; set; } = [];
}

public class WeeklyUnpaidAlertLine
{
    public int Id { get; set; }
    public int AlertId { get; set; }
    public WeeklyUnpaidAlert Alert { get; set; } = null!;
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public decimal Outstanding { get; set; }
    public decimal Overdue { get; set; }
    public DateOnly OldestUnpaidDate { get; set; }
    public DateTime? LastPaymentDate { get; set; }
    // Sellers who made the unpaid credit sales (each gets their own customers)
    public List<int> SellerIds { get; set; } = [];
}

// Makes scheduled jobs run once per period, including after a restart
public class JobRun
{
    public int Id { get; set; }
    public required string Name { get; set; }
    public required string RunKey { get; set; }
    public DateTime RanAt { get; set; } = DateTime.UtcNow;
}
