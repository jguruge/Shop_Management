using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;
using ShopManagement.Api.Features.Shared.Exceptions;
using ShopManagement.Api.Features.Shared.Settings;

namespace ShopManagement.Api.Features.Inventory.Services;

public record StockChange(
    int ProductId,
    StockMovementType Type,
    decimal Quantity,
    decimal UnitCost,
    string? ReferenceType = null,
    int? ReferenceId = null,
    string? ReferenceNo = null,
    AdjustmentReason? Reason = null,
    string? Note = null);

// The only way stock changes (srs/07 §7.1). Call inside the caller's transaction.
public class StockService(AppDbContext db, SettingsService settings)
{
    public async Task<StockMovement> ApplyAsync(StockChange change, CancellationToken ct = default)
    {
        if (change.Quantity == 0) throw new BusinessRuleException("Quantity cannot be zero.");

        // Atomic update; the row lock is held until the surrounding transaction commits
        var balance = (await db.Database.SqlQuery<decimal>($"""
            UPDATE "Products" SET "StockQuantity" = "StockQuantity" + {change.Quantity}
            WHERE "Id" = {change.ProductId}
            RETURNING "StockQuantity" AS "Value"
            """).ToListAsync(ct)).SingleOrDefault(decimal.MinValue);

        if (balance == decimal.MinValue) throw new NotFoundException(nameof(Product), change.ProductId);

        if (balance < 0 && change.Quantity < 0 && !(await settings.GetAsync(ct)).Sales.AllowNegativeStock)
        {
            var name = await db.Products.Where(p => p.Id == change.ProductId).Select(p => p.Name).FirstAsync(ct);
            throw new BusinessRuleException(
                $"Not enough stock for {name}: only {balance - change.Quantity:0.###} available.", "insufficient_stock");
        }

        var movement = new StockMovement
        {
            ProductId = change.ProductId,
            Type = change.Type,
            Quantity = change.Quantity,
            UnitCost = change.UnitCost,
            BalanceAfter = balance,
            ReferenceType = change.ReferenceType,
            ReferenceId = change.ReferenceId,
            ReferenceNo = change.ReferenceNo,
            Reason = change.Reason,
            Note = change.Note
        };
        db.StockMovements.Add(movement);

        // Keep a tracked Product in sync so later SaveChanges calls don't write a stale value
        var tracked = db.ChangeTracker.Entries<Product>().FirstOrDefault(e => e.Entity.Id == change.ProductId);
        if (tracked is not null)
        {
            // Original and current both become the database value, so EF sees no change to write back
            var property = tracked.Property(p => p.StockQuantity);
            property.OriginalValue = balance;
            property.CurrentValue = balance;
        }
        return movement;
    }
}
