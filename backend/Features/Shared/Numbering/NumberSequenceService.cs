using Microsoft.EntityFrameworkCore;
using ShopManagement.Api.Data;
using ShopManagement.Api.Features.Shared.Time;

namespace ShopManagement.Api.Features.Shared.Numbering;

// Gap-free document numbers such as INV-2026-000123, safe under concurrent use (NFR-05)
public class NumberSequenceService(AppDbContext db)
{
    public async Task<string> NextAsync(string name, string prefix, bool yearly = true, int digits = 6, CancellationToken ct = default)
    {
        var year = yearly ? ShopClock.Today.Year : 0;
        var value = await db.Database.SqlQuery<long>($"""
            INSERT INTO "NumberSequences" ("Name", "Year", "NextValue") VALUES ({name}, {year}, 2)
            ON CONFLICT ("Name", "Year") DO UPDATE SET "NextValue" = "NumberSequences"."NextValue" + 1
            RETURNING "NextValue" - 1 AS "Value"
            """).ToListAsync(ct);

        var number = value[0].ToString().PadLeft(digits, '0');
        return yearly ? $"{prefix}{year}-{number}" : $"{prefix}{number}";
    }
}
