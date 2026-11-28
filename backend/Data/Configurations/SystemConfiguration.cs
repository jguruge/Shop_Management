using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Data.Configurations;

public class NotificationConfiguration : IEntityTypeConfiguration<Notification>
{
    public void Configure(EntityTypeBuilder<Notification> builder)
    {
        builder.Property(n => n.Type).HasMaxLength(40);
        builder.Property(n => n.Title).HasMaxLength(200);
        builder.Property(n => n.Body).HasMaxLength(2000);
        builder.HasIndex(n => new { n.UserId, n.IsRead, n.CreatedAt });
    }
}

public class WeeklyUnpaidAlertConfiguration : IEntityTypeConfiguration<WeeklyUnpaidAlert>
{
    public void Configure(EntityTypeBuilder<WeeklyUnpaidAlert> builder)
    {
        builder.HasIndex(a => a.WeekEnding).IsUnique();
        builder.HasMany(a => a.Lines).WithOne(l => l.Alert).HasForeignKey(l => l.AlertId);
    }
}

public class JobRunConfiguration : IEntityTypeConfiguration<JobRun>
{
    public void Configure(EntityTypeBuilder<JobRun> builder)
    {
        builder.Property(j => j.Name).HasMaxLength(60);
        builder.Property(j => j.RunKey).HasMaxLength(60);
        builder.HasIndex(j => new { j.Name, j.RunKey }).IsUnique();
    }
}

public class ExpenseTypeConfiguration : IEntityTypeConfiguration<ExpenseType>
{
    private static readonly DateTime SeedDate = new(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    public void Configure(EntityTypeBuilder<ExpenseType> builder)
    {
        builder.Property(t => t.Name).HasMaxLength(60);
        builder.HasIndex(t => t.Name).IsUnique();
        var names = new[] { "Rent", "Electricity", "Water", "Telephone/Internet", "Salaries", "Transport",
            "Repairs", "Stationery", "Tea/Meals", "Bank charges", "Other" };
        builder.HasData(names.Select((n, i) => new ExpenseType { Id = i + 1, Name = n, CreatedAt = SeedDate }));
    }
}

public class SettingConfiguration : IEntityTypeConfiguration<Setting>
{
    public void Configure(EntityTypeBuilder<Setting> builder)
    {
        builder.Property(s => s.Key).HasMaxLength(60);
        builder.Property(s => s.Value).HasColumnType("jsonb");
        builder.HasIndex(s => s.Key).IsUnique();
    }
}

public class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> builder)
    {
        builder.ToTable("AuditLog");
        builder.Property(a => a.Action).HasMaxLength(20);
        builder.Property(a => a.EntityType).HasMaxLength(60);
        builder.Property(a => a.EntityId).HasMaxLength(40);
        builder.Property(a => a.Username).HasMaxLength(50);
        builder.Property(a => a.ChangesJson).HasColumnType("jsonb");
        builder.HasIndex(a => a.OccurredAt);
        builder.HasIndex(a => new { a.EntityType, a.EntityId });
    }
}

public class NumberSequenceConfiguration : IEntityTypeConfiguration<NumberSequence>
{
    public void Configure(EntityTypeBuilder<NumberSequence> builder)
    {
        builder.Property(s => s.Name).HasMaxLength(30);
        builder.HasIndex(s => new { s.Name, s.Year }).IsUnique();
    }
}

public class ShopDocumentConfiguration : IEntityTypeConfiguration<ShopDocument>
{
    public void Configure(EntityTypeBuilder<ShopDocument> builder)
    {
        builder.ToTable("Documents");
        builder.Property(d => d.Name).HasMaxLength(150);
        builder.Property(d => d.Notes).HasMaxLength(1000);
        builder.Property(d => d.FileName).HasMaxLength(200);
        builder.Property(d => d.ContentType).HasMaxLength(150);
        builder.Property(d => d.StorageKey).HasMaxLength(300);
        builder.HasIndex(d => d.CreatedAt);
    }
}

public class DocumentCategoryConfiguration : IEntityTypeConfiguration<DocumentCategory>
{
    public void Configure(EntityTypeBuilder<DocumentCategory> builder)
    {
        builder.ToTable("DocumentCategories");
        builder.Property(c => c.Name).HasMaxLength(80);
        builder.HasIndex(c => c.Name).IsUnique();
    }
}
