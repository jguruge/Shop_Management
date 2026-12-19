using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Data.Configurations;

public class SupplierConfiguration : IEntityTypeConfiguration<Supplier>
{
    public void Configure(EntityTypeBuilder<Supplier> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(150);
        builder.Property(s => s.InvoiceDateFormat).HasMaxLength(20);
        builder.HasIndex(s => s.Name).IsUnique();
    }
}

public class SupplierItemMappingConfiguration : IEntityTypeConfiguration<SupplierItemMapping>
{
    public void Configure(EntityTypeBuilder<SupplierItemMapping> builder)
    {
        builder.Property(m => m.SupplierItemCode).HasMaxLength(60);
        builder.Property(m => m.DescriptionKey).HasMaxLength(200);
        builder.Property(m => m.PackUnitCode).HasMaxLength(10);
        builder.Property(m => m.UnitFactor).HasPrecision(18, 3);
        builder.HasIndex(m => new { m.SupplierId, m.SupplierItemCode });
        builder.HasIndex(m => new { m.SupplierId, m.DescriptionKey });
    }
}

public class PurchaseInvoiceConfiguration : IEntityTypeConfiguration<PurchaseInvoice>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoice> builder)
    {
        builder.Property(i => i.SupplierInvoiceNo).HasMaxLength(50);
        builder.Property(i => i.TotalLitres).HasPrecision(18, 3);
        builder.HasIndex(i => new { i.SupplierId, i.SupplierInvoiceNo }).IsUnique();
        builder.HasIndex(i => i.InvoiceDate);
        builder.HasMany(i => i.Lines).WithOne(l => l.PurchaseInvoice).HasForeignKey(l => l.PurchaseInvoiceId);
        builder.HasMany(i => i.Documents).WithOne(d => d.PurchaseInvoice).HasForeignKey(d => d.PurchaseInvoiceId);
    }
}

public class PurchaseInvoiceLineConfiguration : IEntityTypeConfiguration<PurchaseInvoiceLine>
{
    public void Configure(EntityTypeBuilder<PurchaseInvoiceLine> builder)
    {
        builder.Property(l => l.PackQty).HasPrecision(18, 3);
        builder.Property(l => l.Litres).HasPrecision(18, 3);
        builder.Property(l => l.UnitFactor).HasPrecision(18, 3);
        builder.Property(l => l.StockQty).HasPrecision(18, 3);
        builder.Property(l => l.PackUnitCode).HasMaxLength(10);
    }
}

public class InvoiceDocumentConfiguration : IEntityTypeConfiguration<InvoiceDocument>
{
    public void Configure(EntityTypeBuilder<InvoiceDocument> builder)
    {
        builder.Property(d => d.FileHash).HasMaxLength(64);
        builder.Property(d => d.OcrResultJson).HasColumnType("jsonb");
        builder.Property(d => d.OcrError).HasMaxLength(2000);
        builder.HasIndex(d => d.FileHash).IsUnique();
    }
}

public class CustomerConfiguration : IEntityTypeConfiguration<Customer>
{
    public void Configure(EntityTypeBuilder<Customer> builder)
    {
        builder.Property(c => c.Code).HasMaxLength(20);
        builder.Property(c => c.Name).HasMaxLength(150);
        builder.Property(c => c.Mobile).HasMaxLength(20);
        builder.Property(c => c.NicOrBrn).HasMaxLength(20);
        builder.HasIndex(c => c.Code).IsUnique();
        builder.HasIndex(c => c.Mobile).IsUnique();
        builder.HasIndex(c => c.Name);
        builder.HasMany(c => c.Vehicles).WithOne(v => v.Customer).HasForeignKey(v => v.CustomerId);
    }
}

public class CustomerVehicleConfiguration : IEntityTypeConfiguration<CustomerVehicle>
{
    public void Configure(EntityTypeBuilder<CustomerVehicle> builder)
    {
        builder.Property(v => v.VehicleNo).HasMaxLength(20);
        builder.HasIndex(v => v.VehicleNo);
    }
}

public class SaleConfiguration : IEntityTypeConfiguration<Sale>
{
    public void Configure(EntityTypeBuilder<Sale> builder)
    {
        builder.Property(s => s.SaleNo).HasMaxLength(30);
        builder.Property(s => s.VehicleNo).HasMaxLength(20);
        builder.HasIndex(s => s.SaleNo).IsUnique();
        builder.HasIndex(s => s.SaleDate);
        builder.HasOne(s => s.Seller).WithMany().HasForeignKey(s => s.SellerId);
        builder.HasOne(s => s.Customer).WithMany(c => c.Sales).HasForeignKey(s => s.CustomerId);
        builder.HasMany(s => s.Items).WithOne(i => i.Sale).HasForeignKey(i => i.SaleId);
        builder.HasMany(s => s.Payments).WithOne(p => p.Sale).HasForeignKey(p => p.SaleId);
        builder.HasOne(s => s.Credit).WithOne(c => c.Sale).HasForeignKey<CreditSale>(c => c.SaleId);
    }
}

public class SaleItemConfiguration : IEntityTypeConfiguration<SaleItem>
{
    public void Configure(EntityTypeBuilder<SaleItem> builder)
    {
        builder.Property(i => i.Quantity).HasPrecision(18, 3);
        builder.Property(i => i.ReturnedQuantity).HasPrecision(18, 3);
        builder.Property(i => i.UnitCost).HasPrecision(18, 4);
        builder.Property(i => i.UnitFactor).HasPrecision(18, 6).HasDefaultValue(1m);
        builder.Property(i => i.UnitLabel).HasMaxLength(30);
        builder.Property(i => i.ManualName).HasMaxLength(200);
        builder.HasOne<ProductSellUnit>().WithMany().HasForeignKey(i => i.SellUnitId);
    }
}

public class SalesReturnConfiguration : IEntityTypeConfiguration<SalesReturn>
{
    public void Configure(EntityTypeBuilder<SalesReturn> builder)
    {
        builder.Property(r => r.ReturnNo).HasMaxLength(30);
        builder.HasIndex(r => r.ReturnNo).IsUnique();
        builder.HasMany(r => r.Items).WithOne(i => i.SalesReturn).HasForeignKey(i => i.SalesReturnId);
    }
}

public class SalesReturnItemConfiguration : IEntityTypeConfiguration<SalesReturnItem>
{
    public void Configure(EntityTypeBuilder<SalesReturnItem> builder) =>
        builder.Property(i => i.Quantity).HasPrecision(18, 3);
}

public class CreditSaleConfiguration : IEntityTypeConfiguration<CreditSale>
{
    public void Configure(EntityTypeBuilder<CreditSale> builder)
    {
        builder.HasIndex(c => c.SaleId).IsUnique();
        builder.HasIndex(c => new { c.CustomerId, c.Status });
        builder.HasIndex(c => c.DueDate);
    }
}

public class CustomerPaymentConfiguration : IEntityTypeConfiguration<CustomerPayment>
{
    public void Configure(EntityTypeBuilder<CustomerPayment> builder)
    {
        builder.Property(p => p.ReceiptNo).HasMaxLength(30);
        builder.HasIndex(p => p.ReceiptNo).IsUnique();
        builder.HasIndex(p => new { p.CustomerId, p.PaymentDate });
        builder.HasMany(p => p.Allocations).WithOne(a => a.CustomerPayment).HasForeignKey(a => a.CustomerPaymentId);
    }
}

public class PurchaseRequestConfiguration : IEntityTypeConfiguration<PurchaseRequest>
{
    public void Configure(EntityTypeBuilder<PurchaseRequest> builder)
    {
        builder.Property(r => r.RequestNo).HasMaxLength(30);
        builder.HasIndex(r => r.RequestNo).IsUnique();
        builder.HasIndex(r => r.RequestDate);
        builder.Property(r => r.Notes).HasMaxLength(1000);
        builder.HasMany(r => r.Lines).WithOne(l => l.PurchaseRequest).HasForeignKey(l => l.PurchaseRequestId);
    }
}

public class PurchaseRequestLineConfiguration : IEntityTypeConfiguration<PurchaseRequestLine>
{
    public void Configure(EntityTypeBuilder<PurchaseRequestLine> builder)
    {
        builder.ToTable("PurchaseRequestLines");
        builder.Property(l => l.ItemName).HasMaxLength(200);
        builder.Property(l => l.ItemCode).HasMaxLength(60);
        builder.Property(l => l.Quantity).HasPrecision(18, 3);
        builder.Property(l => l.Unit).HasMaxLength(30);
        builder.Property(l => l.Description).HasMaxLength(500);
    }
}
