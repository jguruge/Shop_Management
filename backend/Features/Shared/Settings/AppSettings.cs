namespace ShopManagement.Api.Features.Shared.Settings;

// Admin-editable settings (srs/17-settings.md); secrets stay in .env
public record AppSettings
{
    public ShopProfile Shop { get; init; } = new();
    public SalesSettings Sales { get; init; } = new();
    public CreditSettings Credit { get; init; } = new();
    public WeeklyAlertSettings WeeklyAlert { get; init; } = new();
    public StockSettings Stock { get; init; } = new();
    public QrSettings Qr { get; init; } = new();
    public NumberingSettings Numbering { get; init; } = new();
    public MessageTemplates Templates { get; init; } = new();
}

public record ShopProfile
{
    public string Name { get; init; } = "Jayashan Motors & Oil Mart";
    public string? Address { get; init; } = "Sampath, Batagoda, Galpatha, Kalutara";
    public string? Phone { get; init; } = "034 225 1358";
    public string? Email { get; init; }
    public string? VatNo { get; init; }
    public string ReceiptFooter { get; init; } = "Thank you! Goods sold are not returnable without receipt.";
}

public record SalesSettings
{
    public bool AllowNegativeStock { get; init; }
    public decimal MaxSellerDiscountPercent { get; init; } = 5;
    // FR-EX-03: Sellers can record cash expenses up to this amount
    public decimal PettyCashLimit { get; init; } = 5000;
}

public record CreditSettings
{
    public int DefaultCreditPeriodDays { get; init; } = 30;
    public bool BlockWhenOverLimit { get; init; } = true;
    public int BlockWhenOverdueDays { get; init; } = 30;
}

public record WeeklyAlertSettings
{
    public DayOfWeek Day { get; init; } = DayOfWeek.Saturday;
    public int Hour { get; init; } = 18;
    public int Minute { get; init; }
    // Also include unpaid credit older than this many days even if not yet due
    public int IncludeNotDueOlderThanDays { get; init; } = 7;
}

public record StockSettings
{
    public string CostingMethod { get; init; } = "LastCost"; // LastCost | WeightedAverage
}

public record QrSettings
{
    public string BaseUrl { get; init; } = "http://localhost:5173/p/";
    public bool ShowPriceOnLabel { get; init; } = true;
    // FR-QR-30: unauthenticated scans see a limited public page (off by default)
    public bool PublicPage { get; init; }
    public string DefaultLabelSize { get; init; } = "50x30";
}

public record NumberingSettings
{
    public string SalePrefix { get; init; } = "INV-";
    public string ReceiptPrefix { get; init; } = "PAY-";
    public string ReturnPrefix { get; init; } = "RET-";
    public string CustomerPrefix { get; init; } = "CUS-";
}

public record MessageTemplates
{
    public string PaymentReminderEn { get; init; } =
        "Dear {name}, your balance at {shop} is LKR {balance}, due since {date}. Please settle at your earliest. Thank you.";
    public string PaymentReminderSi { get; init; } =
        "හිතවත් {name}, {shop} හි ඔබගේ හිඟ මුදල රු. {balance} කි ({date} සිට). කරුණාකර ඉක්මනින් ගෙවන්න. ස්තූතියි.";
}
