using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Diagnostics;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.CurrentUser;

namespace ShopManagement.Api.Features.Shared.Auditing;

// Stamps CreatedBy/UpdatedBy and writes an AuditLog row with before/after values (FR-SEC-30..34)
public class AuditSaveChangesInterceptor(ICurrentUser currentUser) : SaveChangesInterceptor
{
    // High-volume or derived tables that are not worth auditing row by row
    private static readonly HashSet<Type> Skip =
    [
        typeof(AuditLogEntry), typeof(Notification), typeof(JobRun), typeof(NumberSequence), typeof(RefreshToken),
        typeof(StockMovement), typeof(WeeklyUnpaidAlert), typeof(WeeklyUnpaidAlertLine), typeof(ReminderLog)
    ];

    private static readonly HashSet<string> SecretProperties = ["PasswordHash", "ApprovalPinHash", "TokenHash"];

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context is not null) Stamp(eventData.Context);
        return base.SavingChangesAsync(eventData, result, cancellationToken);
    }

    public override InterceptionResult<int> SavingChanges(DbContextEventData eventData, InterceptionResult<int> result)
    {
        if (eventData.Context is not null) Stamp(eventData.Context);
        return base.SavingChanges(eventData, result);
    }

    private void Stamp(DbContext context)
    {
        var userId = currentUser.Id;
        var now = DateTime.UtcNow;
        var pending = new List<(EntityEntry Entry, AuditLogEntry Log)>();

        foreach (var entry in context.ChangeTracker.Entries().ToList())
        {
            if (entry.State is not (EntityState.Added or EntityState.Modified or EntityState.Deleted)) continue;

            if (entry.Entity is BaseEntity entity)
            {
                if (entry.State == EntityState.Added)
                {
                    entity.CreatedAt = now;
                    entity.CreatedById ??= userId;
                }
                else if (entry.State == EntityState.Modified)
                {
                    entity.UpdatedAt = now;
                    entity.UpdatedById = userId;
                }
            }

            if (Skip.Contains(entry.Entity.GetType())) continue;

            var changes = new Dictionary<string, object?>();
            foreach (var prop in entry.Properties)
            {
                var name = prop.Metadata.Name;
                if (name is "CreatedAt" or "UpdatedAt" or "CreatedById" or "UpdatedById") continue;
                var secret = SecretProperties.Contains(name);

                switch (entry.State)
                {
                    case EntityState.Added:
                        changes[name] = secret ? "***" : prop.CurrentValue;
                        break;
                    case EntityState.Deleted:
                        changes[name] = secret ? "***" : prop.OriginalValue;
                        break;
                    case EntityState.Modified when prop.IsModified && !Equals(prop.OriginalValue, prop.CurrentValue):
                        changes[name] = secret ? new { from = "***", to = "***" } : new { from = prop.OriginalValue, to = prop.CurrentValue };
                        break;
                }
            }

            if (entry.State == EntityState.Modified && changes.Count == 0) continue;

            var log = new AuditLogEntry
            {
                UserId = userId,
                Username = currentUser.Username,
                Action = entry.State.ToString(),
                EntityType = entry.Entity.GetType().Name,
                ChangesJson = JsonSerializer.Serialize(changes),
                OccurredAt = now
            };
            pending.Add((entry, log));
        }

        foreach (var (entry, log) in pending)
        {
            // Ids of added rows are only known after saving; the key is read again in SavedChanges
            log.EntityId = entry.State == EntityState.Added ? null : KeyOf(entry);
            context.Set<AuditLogEntry>().Add(log);
            _pendingAdds[log] = entry;
        }
    }

    private readonly Dictionary<AuditLogEntry, EntityEntry> _pendingAdds = [];

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData, int result, CancellationToken cancellationToken = default)
    {
        await FillAddedKeysAsync(eventData.Context, cancellationToken);
        return await base.SavedChangesAsync(eventData, result, cancellationToken);
    }

    private async Task FillAddedKeysAsync(DbContext? context, CancellationToken ct)
    {
        if (context is null || _pendingAdds.Count == 0) return;
        var missing = _pendingAdds.Where(p => p.Key.EntityId is null).ToList();
        _pendingAdds.Clear();
        if (missing.Count == 0) return;

        foreach (var (log, entry) in missing)
            log.EntityId = KeyOf(entry);
        await context.SaveChangesAsync(ct);
    }

    private static string? KeyOf(EntityEntry entry) =>
        string.Join("-", entry.Metadata.FindPrimaryKey()?.Properties.Select(p => entry.Property(p.Name).CurrentValue) ?? []);
}
