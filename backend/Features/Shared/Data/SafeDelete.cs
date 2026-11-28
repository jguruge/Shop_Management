using Microsoft.EntityFrameworkCore;
using Npgsql;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Shared.Exceptions;

namespace ShopManagement.Api.Features.Shared.Data;

public static class SafeDelete
{
    // Saves a delete; if another record still points at it, explain instead of failing with a database error
    public static async Task SaveAsync(AppDbContext db, string inUseMessage, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.ForeignKeyViolation })
        {
            db.ChangeTracker.Clear();
            throw new BusinessRuleException(inUseMessage, "in_use");
        }
    }
}
