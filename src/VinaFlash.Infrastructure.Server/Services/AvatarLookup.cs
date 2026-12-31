using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Tra ảnh đại diện của nhiều người trong một truy vấn; ai chưa tự chọn thì dùng ảnh mặc định ổn định theo mã.</summary>
public static class AvatarLookup
{
    public static async Task<Func<Guid, AvatarConfigDto>> LoadAvatarsAsync(this AppDbContext db, IReadOnlyCollection<Guid> userIds, DateTime now, CancellationToken ct)
    {
        var saved = await db.UserAvatars.AsNoTracking()
            .Where(a => userIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);
        var parts = await db.AvatarParts.IgnoreQueryFilters().AsNoTracking()
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, ct);
        var achievements = await db.UserAchievements.AsNoTracking()
            .Where(a => userIds.Contains(a.UserId) && a.Achievement != null)
            .Select(a => new { a.UserId, a.Achievement!.Code }).ToListAsync(ct);
        var unlocked = achievements.GroupBy(a => a.UserId).ToDictionary(g => g.Key, g => g.Select(a => a.Code).ToHashSet(StringComparer.OrdinalIgnoreCase));
        var inventory = await db.UserInventoryItems.AsNoTracking()
            .Where(i => userIds.Contains(i.UserId) && i.Quantity > 0 && (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) && i.ShopItem != null)
            .Select(i => new { i.UserId, i.ShopItem!.Code }).ToListAsync(ct);
        var owned = inventory.GroupBy(i => i.UserId).ToDictionary(g => g.Key, g => g.Select(i => i.Code).ToHashSet(StringComparer.OrdinalIgnoreCase));
        return id =>
        {
            var defaults = AvatarDefaults.For(id);
            var look = saved.TryGetValue(id, out var a)
                ? new AvatarConfigDto(a.BackgroundCode, a.BodyCode, a.FaceCode, a.HairCode, a.HatCode, a.AccessoryCode, a.FrameCode)
                : defaults;
            bool Available(string code) => parts.TryGetValue(code, out var part) && !part.IsDeleted && part.IsActive &&
                (part.IsDefault || part.UnlockSource == AvatarUnlockSource.FreeDefault ||
                 (part.UnlockSource is AvatarUnlockSource.Shop or AvatarUnlockSource.Event && part.ShopItemCode is not null &&
                    owned.TryGetValue(id, out var codes) && codes.Contains(part.ShopItemCode)) ||
                 (part.UnlockSource == AvatarUnlockSource.Achievement && part.RequiredAchievementCode is not null &&
                    unlocked.TryGetValue(id, out var badges) && badges.Contains(part.RequiredAchievementCode)));
            string Effective(string? code, string fallback, string basic) => code is not null && Available(code) ? code : Available(fallback) ? fallback : basic;
            return new AvatarConfigDto(Effective(look.BackgroundCode, defaults.BackgroundCode, "bg_sky"),
                Effective(look.BodyCode, defaults.BodyCode, "body_hoodie_green"), Effective(look.FaceCode, defaults.FaceCode, "face_happy"),
                Effective(look.HairCode, defaults.HairCode, "hair_short_dark"), Effective(look.HatCode, "hat_none", "hat_none"),
                Effective(look.AccessoryCode, defaults.AccessoryCode ?? "acc_none", "acc_none"), Effective(look.FrameCode, "frame_none", "frame_none"));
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
