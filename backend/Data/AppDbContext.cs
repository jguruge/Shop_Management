using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Data;

public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<User> Users => Set<User>();
    public DbSet<Role> Roles => Set<Role>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<ProductType> ProductTypes => Set<ProductType>();
    public DbSet<AttributeDefinition> AttributeDefinitions => Set<AttributeDefinition>();
    public DbSet<Brand> Brands => Set<Brand>();
    public DbSet<Unit> Units => Set<Unit>();
    public DbSet<Vehicle> Vehicles => Set<Vehicle>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<FilterCatalogItem> FilterCatalog => Set<FilterCatalogItem>();
    public DbSet<ProductCatalogItem> ProductCatalog => Set<ProductCatalogItem>();
    public DbSet<PriceListImport> PriceListImports => Set<PriceListImport>();
    public DbSet<ProductAttributeValue> ProductAttributeValues => Set<ProductAttributeValue>();
    public DbSet<ProductPartNumber> ProductPartNumbers => Set<ProductPartNumber>();
    public DbSet<ProductVehicle> ProductVehicles => Set<ProductVehicle>();
    public DbSet<ProductSellUnit> ProductSellUnits => Set<ProductSellUnit>();
    public DbSet<PriceHistory> PriceHistory => Set<PriceHistory>();

    public DbSet<StockMovement> StockMovements => Set<StockMovement>();

    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierItemMapping> SupplierItemMappings => Set<SupplierItemMapping>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<PurchaseInvoice> PurchaseInvoices => Set<PurchaseInvoice>();
    public DbSet<PurchaseRequest> PurchaseRequests => Set<PurchaseRequest>();
    public DbSet<ShopDocument> Documents => Set<ShopDocument>();
    public DbSet<DocumentCategory> DocumentCategories => Set<DocumentCategory>();
    public DbSet<PurchaseInvoiceLine> PurchaseInvoiceLines => Set<PurchaseInvoiceLine>();
    public DbSet<InvoiceDocument> InvoiceDocuments => Set<InvoiceDocument>();

    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerVehicle> CustomerVehicles => Set<CustomerVehicle>();

    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SalePayment> SalePayments => Set<SalePayment>();
    public DbSet<SalesReturn> SalesReturns => Set<SalesReturn>();
    public DbSet<SalesReturnItem> SalesReturnItems => Set<SalesReturnItem>();

    public DbSet<CreditSale> CreditSales => Set<CreditSale>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();
    public DbSet<PaymentAllocation> PaymentAllocations => Set<PaymentAllocation>();
    public DbSet<FollowUpNote> FollowUpNotes => Set<FollowUpNote>();
    public DbSet<ReminderLog> ReminderLogs => Set<ReminderLog>();

    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<WeeklyUnpaidAlert> WeeklyUnpaidAlerts => Set<WeeklyUnpaidAlert>();
    public DbSet<WeeklyUnpaidAlertLine> WeeklyUnpaidAlertLines => Set<WeeklyUnpaidAlertLine>();
    public DbSet<JobRun> JobRuns => Set<JobRun>();

    public DbSet<ExpenseType> ExpenseTypes => Set<ExpenseType>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CashSession> CashSessions => Set<CashSession>();
    public DbSet<CashMovement> CashMovements => Set<CashMovement>();

    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<AuditLogEntry> AuditLog => Set<AuditLogEntry>();
    public DbSet<NumberSequence> NumberSequences => Set<NumberSequence>();

    // Children deleted together with their parent; every other relationship is Restrict
    private static readonly HashSet<Type> OptionalLinksOnly = [typeof(ProductCatalogItem), typeof(PurchaseRequestLine)];

    private static readonly HashSet<Type> CascadeFromParent =
    [
        typeof(AttributeDefinition), typeof(ProductAttributeValue), typeof(ProductPartNumber), typeof(ProductVehicle), typeof(ProductSellUnit),
        typeof(PurchaseInvoiceLine), typeof(SaleItem), typeof(SalePayment), typeof(SalesReturnItem),
        typeof(PaymentAllocation), typeof(WeeklyUnpaidAlertLine), typeof(CustomerVehicle), typeof(CashMovement),
        typeof(RefreshToken), typeof(ProductCatalogItem), typeof(PurchaseRequestLine)
    ];

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        foreach (var fk in modelBuilder.Model.GetEntityTypes().SelectMany(e => e.GetForeignKeys()))
        {
            // A child goes with its parent; its optional links (a listed product's Sakura entry, a request line's product) are only cleared
            fk.DeleteBehavior = fk.DeclaringEntityType.ClrType == typeof(SaleItem) && fk.PrincipalEntityType.ClrType == typeof(Product)
                ? DeleteBehavior.Restrict
                : CascadeFromParent.Contains(fk.DeclaringEntityType.ClrType) && (fk.IsRequired || !OptionalLinksOnly.Contains(fk.DeclaringEntityType.ClrType))
                ? DeleteBehavior.Cascade
                : fk.IsRequired ? DeleteBehavior.Restrict : DeleteBehavior.SetNull;
        }
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        configurationBuilder.Properties<decimal>().HavePrecision(18, 2);
        configurationBuilder.Properties<string>().HaveMaxLength(500);

        StoreAsString<AttributeDataType>(configurationBuilder);
        StoreAsString<BrandKind>(configurationBuilder);
        StoreAsString<ProductStatus>(configurationBuilder);
        StoreAsString<PartNumberKind>(configurationBuilder);
        StoreAsString<StockMovementType>(configurationBuilder);
        StoreAsString<AdjustmentReason>(configurationBuilder);
        StoreAsString<PurchaseInvoiceStatus>(configurationBuilder);
        StoreAsString<InvoiceSource>(configurationBuilder);
        StoreAsString<PurchasePaymentType>(configurationBuilder);
        StoreAsString<OcrStatus>(configurationBuilder);
        StoreAsString<PaymentMethod>(configurationBuilder);
        StoreAsString<CustomerType>(configurationBuilder);
        StoreAsString<CustomerStatus>(configurationBuilder);
        StoreAsString<PriceLevel>(configurationBuilder);
        StoreAsString<SaleStatus>(configurationBuilder);
        StoreAsString<CreditStatus>(configurationBuilder);
        StoreAsString<RecordStatus>(configurationBuilder);
        StoreAsString<ReminderChannel>(configurationBuilder);
        StoreAsString<CashMovementType>(configurationBuilder);
        StoreAsString<FilterKind>(configurationBuilder);
        StoreAsString<PriceListImportStatus>(configurationBuilder);
        StoreAsString<PurchaseRequestStatus>(configurationBuilder);
    }

    private static void StoreAsString<TEnum>(ModelConfigurationBuilder builder) where TEnum : struct, Enum
    {
        builder.Properties<TEnum>().HaveConversion<string>().HaveMaxLength(30);
        builder.Properties<TEnum?>().HaveConversion<string>().HaveMaxLength(30);
    }
}
