using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Data.Configurations;

public class CategoryConfiguration : IEntityTypeConfiguration<Category>
{
    public void Configure(EntityTypeBuilder<Category> builder)
    {
        builder.Property(c => c.Name).HasMaxLength(100);
        builder.HasIndex(c => new { c.ParentId, c.Name }).IsUnique().AreNullsDistinct(false);
        builder.HasOne(c => c.Parent).WithMany(c => c.Children).HasForeignKey(c => c.ParentId);
    }
}

public class ProductTypeConfiguration : IEntityTypeConfiguration<ProductType>
{
    public void Configure(EntityTypeBuilder<ProductType> builder)
    {
        builder.Property(t => t.Name).HasMaxLength(100);
        builder.HasIndex(t => t.Name).IsUnique();
        builder.HasMany(t => t.Attributes).WithOne(a => a.ProductType).HasForeignKey(a => a.ProductTypeId);
    }
}

public class AttributeDefinitionConfiguration : IEntityTypeConfiguration<AttributeDefinition>
{
    public void Configure(EntityTypeBuilder<AttributeDefinition> builder)
    {
        builder.Property(a => a.Name).HasMaxLength(100);
        builder.Property(a => a.Code).HasMaxLength(60);
        builder.Property(a => a.Unit).HasMaxLength(20);
        builder.Property(a => a.MinValue).HasPrecision(18, 4);
        builder.Property(a => a.MaxValue).HasPrecision(18, 4);
        builder.HasIndex(a => new { a.ProductTypeId, a.Code }).IsUnique();
    }
}

public class BrandConfiguration : IEntityTypeConfiguration<Brand>
{
    public void Configure(EntityTypeBuilder<Brand> builder)
    {
        builder.Property(b => b.Name).HasMaxLength(100);
        builder.HasIndex(b => b.Name).IsUnique();
    }
}

public class UnitConfiguration : IEntityTypeConfiguration<Unit>
{
    private static readonly DateTime SeedDate = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<Unit> builder)
    {
        builder.Property(u => u.Name).HasMaxLength(50);
        builder.Property(u => u.Symbol).HasMaxLength(10);
        builder.HasIndex(u => u.Name).IsUnique();
        builder.HasData(
            new Unit { Id = 1, Name = "Piece", Symbol = "pcs", CreatedAt = SeedDate },
            new Unit { Id = 2, Name = "Set", Symbol = "set", CreatedAt = SeedDate },
            new Unit { Id = 3, Name = "Pair", Symbol = "pr", CreatedAt = SeedDate },
            new Unit { Id = 4, Name = "Litre", Symbol = "L", AllowsDecimal = true, CreatedAt = SeedDate },
            new Unit { Id = 5, Name = "Can", Symbol = "can", CreatedAt = SeedDate },
            new Unit { Id = 6, Name = "Bottle", Symbol = "btl", CreatedAt = SeedDate },
            new Unit { Id = 7, Name = "Drum", Symbol = "DR", CreatedAt = SeedDate },
            new Unit { Id = 8, Name = "Kilogram", Symbol = "kg", AllowsDecimal = true, CreatedAt = SeedDate },
            new Unit { Id = 9, Name = "Box", Symbol = "box", CreatedAt = SeedDate },
            new Unit { Id = 10, Name = "Metre", Symbol = "m", AllowsDecimal = true, CreatedAt = SeedDate });
    }
}

public class VehicleConfiguration : IEntityTypeConfiguration<Vehicle>
{
    public void Configure(EntityTypeBuilder<Vehicle> builder)
    {
        builder.Property(v => v.Make).HasMaxLength(60);
        builder.Property(v => v.Model).HasMaxLength(80);
        builder.HasIndex(v => new { v.Make, v.Model });
    }
}

public class FilterCatalogItemConfiguration : IEntityTypeConfiguration<FilterCatalogItem>
{
    public void Configure(EntityTypeBuilder<FilterCatalogItem> builder)
    {
        builder.ToTable("FilterCatalog");
        builder.Property(f => f.Brand).HasMaxLength(50);
        builder.Property(f => f.PartNo).HasMaxLength(30);
        builder.Property(f => f.MakerNo).HasMaxLength(30);
        builder.Property(f => f.CrossReference).HasMaxLength(30);
        builder.Property(f => f.MakeGroup).HasMaxLength(120);
        builder.Property(f => f.Applications).HasMaxLength(500);
        builder.Property(f => f.ListPrice).HasPrecision(18, 2);
        builder.Property(f => f.Source).HasMaxLength(150);
        builder.HasIndex(f => new { f.Brand, f.Kind, f.PartNo, f.MakeGroup }).IsUnique();
        builder.HasIndex(f => f.PartNo);
        builder.HasIndex(f => f.MakerNo);
    }
}

public class PriceListImportConfiguration : IEntityTypeConfiguration<PriceListImport>
{
    public void Configure(EntityTypeBuilder<PriceListImport> builder)
    {
        builder.Property(i => i.Brand).HasMaxLength(50);
        builder.Property(i => i.FileName).HasMaxLength(255);
        builder.Property(i => i.StorageKey).HasMaxLength(300);
        builder.Property(i => i.FileHash).HasMaxLength(100);
        builder.Property(i => i.ReaderChoice).HasMaxLength(20);
        builder.Property(i => i.Reader).HasMaxLength(50);
        builder.Property(i => i.Edition).HasMaxLength(50);
        builder.Property(i => i.Error).HasMaxLength(1000);
        builder.Property(i => i.RowsJson).HasColumnType("jsonb");
        builder.Property(i => i.AppliedSummary).HasMaxLength(500);
        builder.HasIndex(i => i.FileHash);
    }
}

public class ProductConfiguration : IEntityTypeConfiguration<Product>
{
    public void Configure(EntityTypeBuilder<Product> builder)
    {
        builder.Property(p => p.Name).HasMaxLength(200);
        builder.Property(p => p.Sku).HasMaxLength(30);
        builder.Property(p => p.Barcode).HasMaxLength(50);
        builder.Property(p => p.QrCode).HasMaxLength(16);
        builder.Property(p => p.Description).HasMaxLength(2000);
        builder.Property(p => p.CostPrice).HasPrecision(18, 4);
        builder.Property(p => p.StockQuantity).HasPrecision(18, 3);
        builder.Property(p => p.ReorderLevel).HasPrecision(18, 3);
        builder.Property(p => p.ReorderQuantity).HasPrecision(18, 3);
        builder.Property(p => p.PurchaseUnitFactor).HasPrecision(18, 3);
        builder.HasIndex(p => p.Sku).IsUnique();
        builder.HasIndex(p => p.QrCode).IsUnique();
        builder.HasIndex(p => p.Barcode).IsUnique();
        builder.HasIndex(p => p.Name);
        builder.HasOne(p => p.Supplier).WithMany().HasForeignKey(p => p.SupplierId).OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(p => p.AttributeValues).WithOne(v => v.Product).HasForeignKey(v => v.ProductId);
        builder.HasMany(p => p.PartNumbers).WithOne(n => n.Product).HasForeignKey(n => n.ProductId);
        builder.HasMany(p => p.Vehicles).WithOne(v => v.Product).HasForeignKey(v => v.ProductId);
        builder.HasMany(p => p.SellUnits).WithOne(u => u.Product).HasForeignKey(u => u.ProductId);
    }
}

public class ProductSellUnitConfiguration : IEntityTypeConfiguration<ProductSellUnit>
{
    public void Configure(EntityTypeBuilder<ProductSellUnit> builder)
    {
        builder.Property(u => u.Label).HasMaxLength(30);
        builder.Property(u => u.Factor).HasPrecision(18, 6);
        builder.HasIndex(u => new { u.ProductId, u.Label }).IsUnique();
    }
}

public class ProductAttributeValueConfiguration : IEntityTypeConfiguration<ProductAttributeValue>
{
    public void Configure(EntityTypeBuilder<ProductAttributeValue> builder) =>
        builder.HasIndex(v => new { v.ProductId, v.AttributeDefinitionId }).IsUnique();
}

public class ProductPartNumberConfiguration : IEntityTypeConfiguration<ProductPartNumber>
{
    public void Configure(EntityTypeBuilder<ProductPartNumber> builder)
    {
        builder.Property(n => n.PartNumber).HasMaxLength(60);
        builder.HasIndex(n => n.PartNumber);
    }
}

public class ProductVehicleConfiguration : IEntityTypeConfiguration<ProductVehicle>
{
    public void Configure(EntityTypeBuilder<ProductVehicle> builder) =>
        builder.HasKey(v => new { v.ProductId, v.VehicleId });
}

public class PriceHistoryConfiguration : IEntityTypeConfiguration<PriceHistory>
{
    public void Configure(EntityTypeBuilder<PriceHistory> builder)
    {
        builder.Property(h => h.Field).HasMaxLength(30);
        builder.Property(h => h.OldValue).HasPrecision(18, 4);
        builder.Property(h => h.NewValue).HasPrecision(18, 4);
    }
}

public class StockMovementConfiguration : IEntityTypeConfiguration<StockMovement>
{
    public void Configure(EntityTypeBuilder<StockMovement> builder)
    {
        builder.Property(m => m.Quantity).HasPrecision(18, 3);
        builder.Property(m => m.BalanceAfter).HasPrecision(18, 3);
        builder.Property(m => m.UnitCost).HasPrecision(18, 4);
        builder.Property(m => m.ReferenceType).HasMaxLength(30);
        builder.Property(m => m.ReferenceNo).HasMaxLength(50);
        builder.HasIndex(m => new { m.ProductId, m.OccurredAt });
    }
}

public class ProductCatalogItemConfiguration : IEntityTypeConfiguration<ProductCatalogItem>
{
    public void Configure(EntityTypeBuilder<ProductCatalogItem> builder)
    {
        builder.ToTable("ProductCatalog");
        builder.Property(i => i.Name).HasMaxLength(200);
        builder.Property(i => i.Code).HasMaxLength(60);
        builder.Property(i => i.Applications).HasMaxLength(2000);
        builder.Property(i => i.PackSize).HasPrecision(18, 3);
        builder.Property(i => i.PackUnit).HasMaxLength(20);
        builder.Property(i => i.Source).HasMaxLength(150);
        builder.HasIndex(i => new { i.ProductTypeId, i.Name }).IsUnique();
        builder.HasIndex(i => i.Code).IsUnique().HasFilter("\"Code\" IS NOT NULL");
    }
}
