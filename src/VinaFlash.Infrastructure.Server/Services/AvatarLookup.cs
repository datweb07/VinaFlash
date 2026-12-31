using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Tra ảnh đại diện của nhiều người trong một truy vấn; ai chưa tự chọn thì dùng ảnh mặc định ổn định theo mã.</summary>
internal static class AvatarLookup
{
    public static async Task<Func<Guid, AvatarConfigDto>> LoadAvatarsAsync(this AppDbContext db, IReadOnlyCollection<Guid> userIds, DateTime now, CancellationToken ct)
    {
        var saved = await db.UserAvatars.AsNoTracking()
            .Where(a => userIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);
        var protectedParts = await db.AvatarParts.IgnoreQueryFilters().AsNoTracking()
            .Where(p => !p.IsDefault && p.UnlockSource != AvatarUnlockSource.FreeDefault && p.ShopItemCode != null &&
                (p.UnlockSource == AvatarUnlockSource.Shop || p.UnlockSource == AvatarUnlockSource.Event))
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, ct);
        var inventory = await db.UserInventoryItems.AsNoTracking()
            .Where(i => userIds.Contains(i.UserId) && i.Quantity > 0 && (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) && i.ShopItem != null)
            .Select(i => new { i.UserId, i.ShopItem!.Code }).ToListAsync(ct);
        var owned = inventory.GroupBy(i => i.UserId).ToDictionary(g => g.Key, g => g.Select(i => i.Code).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return id =>
        {
            var defaults = AvatarDefaults.For(id);
            if (!saved.TryGetValue(id, out var a)) return defaults;
            string? Effective(string? code, string? fallback) => code is not null && protectedParts.TryGetValue(code, out var part) &&
                (part.IsDeleted || !part.IsActive || !owned.TryGetValue(id, out var codes) || !codes.Contains(part.ShopItemCode!)) ? fallback : code;
            return new AvatarConfigDto(Effective(a.BackgroundCode, defaults.BackgroundCode)!, Effective(a.BodyCode, defaults.BodyCode)!,
                Effective(a.FaceCode, defaults.FaceCode)!, Effective(a.HairCode, defaults.HairCode)!, Effective(a.HatCode, defaults.HatCode),
                Effective(a.AccessoryCode, defaults.AccessoryCode), Effective(a.FrameCode, defaults.FrameCode));
        };
    }

    public static async Task<Func<Guid, (string? Code, string? Name)>> LoadTitlesAsync(this AppDbContext db, IReadOnlyCollection<Guid> userIds, DateTime now, CancellationToken ct)
    {
        var titles = await (from customization in db.UserProfileCustomizations.AsNoTracking()
                            where userIds.Contains(customization.UserId)
                            join title in db.ProfileTitles.AsNoTracking() on customization.SelectedTitleCode equals title.Code
                            where title.IsActive && (title.IsDefault || title.UnlockSource == AvatarUnlockSource.FreeDefault ||
                                db.UserInventoryItems.Any(i => i.UserId == customization.UserId && i.Quantity > 0 &&
                                    (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) && i.ShopItem != null && i.ShopItem.Code == title.ShopItemCode))
                            select new { customization.UserId, title.Code, title.Name }).ToDictionaryAsync(t => t.UserId, ct);
        return id => titles.TryGetValue(id, out var title) ? (title.Code, title.Name) : (null, null);
    }
}
