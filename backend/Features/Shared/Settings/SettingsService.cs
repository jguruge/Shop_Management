using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using ShopManagement.Api.Data;
using ShopManagement.Api.Domain;

namespace ShopManagement.Api.Features.Shared.Settings;

public class SettingsService(AppDbContext db, IMemoryCache cache)
{
    private const string Key = "app";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public async Task<AppSettings> GetAsync(CancellationToken ct = default) =>
        await cache.GetOrCreateAsync(Key, async _ =>
        {
            var row = await db.Settings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == Key, ct);
            return row is null ? new AppSettings() : JsonSerializer.Deserialize<AppSettings>(row.Value, Json) ?? new AppSettings();
        }) ?? new AppSettings();

    public async Task<AppSettings> SaveAsync(AppSettings settings, CancellationToken ct = default)
    {
        var value = JsonSerializer.Serialize(settings, Json);
        var row = await db.Settings.FirstOrDefaultAsync(s => s.Key == Key, ct);
        if (row is null) db.Settings.Add(new Setting { Key = Key, Value = value });
        else
        {
            row.Value = value;
            row.UpdatedAt = DateTime.UtcNow;
        }
        await db.SaveChangesAsync(ct);
        cache.Remove(Key);
        return settings;
    }
}
