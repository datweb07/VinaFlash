using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public static class ProfileModeration
{
    public static async Task<bool> IsUsernameRejectedAsync(AppDbContext db, Guid userId, string username, CancellationToken ct)
    {
        var target = userId.ToString();
        var history = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.EntityType == "User" && a.EntityId == target && a.Action == "USER_USERNAME_MODERATE" && a.MetadataJson != null)
            .Select(a => a.MetadataJson!).ToListAsync(ct);
        foreach (var json in history)
        {
            using var metadata = JsonDocument.Parse(json);
            if (metadata.RootElement.TryGetProperty("before", out var before) && before.TryGetProperty("username", out var original) &&
                string.Equals(original.GetString(), username, StringComparison.OrdinalIgnoreCase)) return true;
        }
        return false;
    }
}
