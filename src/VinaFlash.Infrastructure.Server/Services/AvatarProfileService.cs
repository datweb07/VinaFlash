using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class AvatarProfileService : IAvatarProfileService
{
    private readonly AppDbContext _db;
    private readonly ILessonProgressService _progressService;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;

    public AvatarProfileService(
        AppDbContext db,
        ILessonProgressService progressService,
        IDateTimeProvider clock,
        IStreakService streakService)
    {
        _db = db;
        _progressService = progressService;
        _clock = clock;
        _streakService = streakService;
    }

    public async Task<CharacterProfileDto> GetMyProfileAsync(Guid userId, CancellationToken ct = default)
    {
        var user = await _db.Users.AsNoTracking().FirstAsync(u => u.Id == userId, ct);
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var customization = await GetOrCreateCustomizationAsync(userId, ct);
        var avatar = await GetOrCreateAvatarAsync(userId, ct);

        int completedLessons = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);

        string? titleName = null;
        if (!string.IsNullOrWhiteSpace(customization.SelectedTitleCode))
        {
            titleName = await _db.ProfileTitles
                .AsNoTracking()
                .Where(t => t.Code == customization.SelectedTitleCode)
                .Select(t => t.Name)
                .FirstOrDefaultAsync(ct);
        }

        var showcasedIds = ParseGuidList(customization.ShowcasedAchievementIdsJson);
        var showcasedBadges = showcasedIds.Count == 0
            ? new List<ShowcasedBadgeDto>()
            : await _db.UserAchievements
                .AsNoTracking()
                .Include(ua => ua.Achievement)
                .Where(ua => ua.UserId == userId && showcasedIds.Contains(ua.AchievementId) && ua.Achievement != null)
                .Select(ua => new ShowcasedBadgeDto(
                    ua.AchievementId,
                    ua.Achievement!.Code,
                    ua.Achievement.Title,
                    ua.Achievement.IconName))
                .ToListAsync(ct);

        return new CharacterProfileDto(
            UserId: userId,
            DisplayName: user.DisplayName,
            Username: customization.Username,
            FriendCode: customization.FriendCode,
            JoinedAtUtc: user.CreatedAt,
            TotalXp: stats.TotalXp,
            CurrentStreak: await _streakService.GetEffectiveAsync(stats, ct),
            LongestStreak: stats.LongestStreak,
            CompletedLessonsCount: completedLessons,
            EstimatedCefrBand: ProfileContentFilter.EstimateCefrBand(stats.TotalXp),
            SelectedTitleCode: customization.SelectedTitleCode,
            SelectedTitleName: titleName,
            Visibility: customization.Visibility,
            Avatar: ToConfigDto(avatar),
            ShowcasedBadges: showcasedBadges);
    }

    public async Task<AvatarWardrobeDto> GetWardrobeAsync(Guid userId, CancellationToken ct = default)
    {
        var avatar = await GetOrCreateAvatarAsync(userId, ct);
        var customization = await GetOrCreateCustomizationAsync(userId, ct);

        var ownedShopCodes = await GetOwnedShopItemCodesAsync(userId, ct);
        var unlockedAchCodes = await GetUnlockedAchievementCodesAsync(userId, ct);

        var allParts = await _db.AvatarParts
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Layer)
            .ThenBy(p => p.SortOrder)
            .ToListAsync(ct);

        var partDtos = allParts.Select(p =>
        {
            bool unlocked = IsPartUnlocked(p, ownedShopCodes, unlockedAchCodes);
            bool equipped = IsPartEquipped(p, avatar);
            return new AvatarPartDto(
                p.Id, p.Code, p.Name, p.Layer, p.AssetKey,
                p.PrimaryColorHex, p.SecondaryColorHex, p.UnlockSource, p.ShopItemCode,
                unlocked, equipped);
        }).ToList();

        var allTitles = await _db.ProfileTitles
            .AsNoTracking()
            .Where(t => t.IsActive)
            .OrderBy(t => t.SortOrder)
            .ToListAsync(ct);

        var titleDtos = allTitles.Select(t => new ProfileTitleDto(
            t.Code,
            t.Name,
            t.Description,
            t.UnlockSource,
            IsUnlocked: t.UnlockSource == AvatarUnlockSource.FreeDefault || t.IsDefault ||
                        (!string.IsNullOrWhiteSpace(t.ShopItemCode) && ownedShopCodes.Contains(t.ShopItemCode)),
            IsSelected: string.Equals(t.Code, customization.SelectedTitleCode, StringComparison.OrdinalIgnoreCase))).ToList();

        var unlockedBadges = await _db.UserAchievements
            .AsNoTracking()
            .Include(ua => ua.Achievement)
            .Where(ua => ua.UserId == userId && ua.Achievement != null)
            .Select(ua => new ShowcasedBadgeDto(
                ua.AchievementId,
                ua.Achievement!.Code,
                ua.Achievement.Title,
                ua.Achievement.IconName))
            .ToListAsync(ct);

        var showcasedIds = ParseGuidList(customization.ShowcasedAchievementIdsJson);

        return new AvatarWardrobeDto(
            Equipped: ToConfigDto(avatar),
            Parts: partDtos,
            Titles: titleDtos,
            UnlockedBadges: unlockedBadges,
            ShowcasedBadgeIds: showcasedIds);
    }

    public async Task<Result<AvatarConfigDto>> UpdateAvatarAsync(
        Guid userId,
        UpdateAvatarRequest request,
        CancellationToken ct = default)
    {
        var allParts = await _db.AvatarParts
            .AsNoTracking()
            .Where(p => p.IsActive)
            .ToDictionaryAsync(p => p.Code, StringComparer.OrdinalIgnoreCase, ct);

        var ownedShopCodes = await GetOwnedShopItemCodesAsync(userId, ct);
        var unlockedAchCodes = await GetUnlockedAchievementCodesAsync(userId, ct);

        var selections = new (AvatarLayerType Layer, string? Code, bool Required)[]
        {
            (AvatarLayerType.Background, request.BackgroundCode, true),
            (AvatarLayerType.Body, request.BodyCode, true),
            (AvatarLayerType.Face, request.FaceCode, true),
            (AvatarLayerType.Hair, request.HairCode, true),
            (AvatarLayerType.Hat, request.HatCode, false),
            (AvatarLayerType.Accessory, request.AccessoryCode, false),
            (AvatarLayerType.Frame, request.FrameCode, false)
        };

        foreach (var (layer, code, required) in selections)
        {
            if (string.IsNullOrWhiteSpace(code))
            {
                if (required)
                {
                    return Result<AvatarConfigDto>.Failure("MISSING_REQUIRED_LAYER", $"Thiếu lớp bắt buộc: {layer}.");
                }
                continue;
            }

            if (!allParts.TryGetValue(code.Trim(), out var part) || part.Layer != layer)
            {
                return Result<AvatarConfigDto>.Failure("INVALID_AVATAR_PART", $"Bộ phận '{code}' không hợp lệ cho lớp {layer}.");
            }

            if (!IsPartUnlocked(part, ownedShopCodes, unlockedAchCodes))
            {
                return Result<AvatarConfigDto>.Failure("PART_NOT_UNLOCKED", $"Bạn chưa mở khóa \"{part.Name}\". Hãy mua ở Cửa hàng hoặc hoàn thành thành tích tương ứng.");
            }
        }

        var avatar = await GetOrCreateAvatarAsync(userId, ct);
        avatar.BackgroundCode = request.BackgroundCode.Trim();
        avatar.BodyCode = request.BodyCode.Trim();
        avatar.FaceCode = request.FaceCode.Trim();
        avatar.HairCode = request.HairCode.Trim();
        avatar.HatCode = string.IsNullOrWhiteSpace(request.HatCode) ? "hat_none" : request.HatCode.Trim();
        avatar.AccessoryCode = string.IsNullOrWhiteSpace(request.AccessoryCode) ? "acc_none" : request.AccessoryCode.Trim();
        avatar.FrameCode = string.IsNullOrWhiteSpace(request.FrameCode) ? "frame_none" : request.FrameCode.Trim();
        avatar.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        return Result<AvatarConfigDto>.Success(ToConfigDto(avatar));
    }

    public async Task<Result<CharacterProfileDto>> UpdateProfileCustomizationAsync(
        Guid userId,
        UpdateProfileCustomizationRequest request,
        CancellationToken ct = default)
    {
        var nameCheck = PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(request.DisplayName, isUsername: false);
        if (!nameCheck.IsAllowed)
        {
            return Result<CharacterProfileDto>.Failure(nameCheck.ErrorCode ?? "INVALID_DISPLAY_NAME", nameCheck.ErrorMessageVi ?? "Tên hiển thị không hợp lệ.");
        }

        string normalizedUsername = request.Username.Trim().ToLowerInvariant();
        var usernameCheck = PrivacyAndModerationPolicy.ValidateDisplayNameOrUsername(normalizedUsername, isUsername: true);
        if (!usernameCheck.IsAllowed)
        {
            return Result<CharacterProfileDto>.Failure(usernameCheck.ErrorCode ?? "INVALID_USERNAME", usernameCheck.ErrorMessageVi ?? "Tên người dùng không hợp lệ.");
        }

        bool usernameTaken = await _db.UserProfileCustomizations
            .AsNoTracking()
            .AnyAsync(c => c.Username == normalizedUsername && c.UserId != userId, ct);

        if (usernameTaken)
        {
            return Result<CharacterProfileDto>.Failure("USERNAME_TAKEN", "Tên người dùng này đã có người dùng. Bạn chọn tên khác nhé.");
        }

        // Kiểm tra quyền sở hữu danh hiệu nếu có chọn
        if (!string.IsNullOrWhiteSpace(request.SelectedTitleCode))
        {
            var title = await _db.ProfileTitles
                .AsNoTracking()
                .FirstOrDefaultAsync(t => t.Code == request.SelectedTitleCode.Trim() && t.IsActive, ct);

            if (title is null)
            {
                return Result<CharacterProfileDto>.Failure("TITLE_NOT_FOUND", "Danh hiệu không tồn tại.");
            }

            var ownedShopCodes = await GetOwnedShopItemCodesAsync(userId, ct);
            bool unlocked = title.UnlockSource == AvatarUnlockSource.FreeDefault || title.IsDefault ||
                            (!string.IsNullOrWhiteSpace(title.ShopItemCode) && ownedShopCodes.Contains(title.ShopItemCode));
            if (!unlocked)
            {
                return Result<CharacterProfileDto>.Failure("TITLE_NOT_UNLOCKED", $"Bạn chưa mở khóa danh hiệu \"{title.Name}\".");
            }
        }

        // Kiểm tra toàn bộ huy hiệu trưng bày đều đã được user mở khóa thật
        if (request.ShowcasedAchievementIds.Count > 0)
        {
            var unlockedIds = (await _db.UserAchievements
                .AsNoTracking()
                .Where(ua => ua.UserId == userId)
                .Select(ua => ua.AchievementId)
                .ToListAsync(ct)).ToHashSet();

            if (request.ShowcasedAchievementIds.Any(id => !unlockedIds.Contains(id)))
            {
                return Result<CharacterProfileDto>.Failure("ACHIEVEMENT_NOT_UNLOCKED", "Chỉ có thể trưng bày các huy hiệu bạn đã mở khóa.");
            }
        }

        var user = await _db.Users.FirstAsync(u => u.Id == userId, ct);
        user.DisplayName = request.DisplayName.Trim();

        var customization = await GetOrCreateCustomizationAsync(userId, ct);
        customization.Username = normalizedUsername;
        customization.SelectedTitleCode = string.IsNullOrWhiteSpace(request.SelectedTitleCode)
            ? null
            : request.SelectedTitleCode.Trim();
        customization.ShowcasedAchievementIdsJson = JsonSerializer.Serialize(request.ShowcasedAchievementIds);
        customization.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);

        var updated = await GetMyProfileAsync(userId, ct);
        return Result<CharacterProfileDto>.Success(updated);
    }

    private async Task<UserAvatar> GetOrCreateAvatarAsync(Guid userId, CancellationToken ct)
    {
        var avatar = await _db.UserAvatars.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (avatar is not null) return avatar;

        var now = _clock.UtcNow;
        var look = AvatarDefaults.For(userId);
        avatar = new UserAvatar
        {
            UserId = userId,
            BackgroundCode = look.BackgroundCode,
            BodyCode = look.BodyCode,
            FaceCode = look.FaceCode,
            HairCode = look.HairCode,
            HatCode = look.HatCode ?? "hat_none",
            AccessoryCode = look.AccessoryCode ?? "acc_none",
            FrameCode = look.FrameCode ?? "frame_none",
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserAvatars.Add(avatar);
        await _db.SaveChangesAsync(ct);
        return avatar;
    }

    private async Task<UserProfileCustomization> GetOrCreateCustomizationAsync(Guid userId, CancellationToken ct)
    {
        var existing = await _db.UserProfileCustomizations.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (existing is not null) return existing;

        var now = _clock.UtcNow;
        string username = $"learner_{userId.ToString("N")[..8]}";
        string friendCode = ProfileContentFilter.GenerateFriendCode();

        // Đảm bảo mã kết bạn duy nhất
        for (int attempt = 0; attempt < 5; attempt++)
        {
            bool exists = await _db.UserProfileCustomizations.AsNoTracking().AnyAsync(c => c.FriendCode == friendCode, ct);
            if (!exists) break;
            friendCode = ProfileContentFilter.GenerateFriendCode();
        }

        var created = new UserProfileCustomization
        {
            UserId = userId,
            Username = username,
            FriendCode = friendCode,
            SelectedTitleCode = "title_learner",
            ShowcasedAchievementIdsJson = "[]",
            Visibility = ProfileVisibility.Private,
            ShowStreakOnProfile = true,
            ShowActivityOnFeed = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserProfileCustomizations.Add(created);
        await _db.SaveChangesAsync(ct);
        return created;
    }

    private async Task<HashSet<string>> GetOwnedShopItemCodesAsync(Guid userId, CancellationToken ct)
    {
        var codes = await _db.UserInventoryItems
            .AsNoTracking()
            .Include(u => u.ShopItem)
            .Where(u => u.UserId == userId && u.Quantity > 0 && u.ShopItem != null)
            .Select(u => u.ShopItem!.Code)
            .ToListAsync(ct);
        return codes.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private async Task<HashSet<string>> GetUnlockedAchievementCodesAsync(Guid userId, CancellationToken ct)
    {
        var codes = await _db.UserAchievements
            .AsNoTracking()
            .Include(ua => ua.Achievement)
            .Where(ua => ua.UserId == userId && ua.Achievement != null)
            .Select(ua => ua.Achievement!.Code)
            .ToListAsync(ct);
        return codes.ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    private static bool IsPartUnlocked(AvatarPart part, HashSet<string> ownedShopCodes, HashSet<string> unlockedAchCodes)
    {
        if (part.IsDefault || part.UnlockSource == AvatarUnlockSource.FreeDefault) return true;
        if (part.UnlockSource is AvatarUnlockSource.Shop or AvatarUnlockSource.Event && !string.IsNullOrWhiteSpace(part.ShopItemCode))
        {
            return ownedShopCodes.Contains(part.ShopItemCode);
        }
        if (part.UnlockSource == AvatarUnlockSource.Achievement && !string.IsNullOrWhiteSpace(part.RequiredAchievementCode))
        {
            return unlockedAchCodes.Contains(part.RequiredAchievementCode);
        }
        return false;
    }

    private static bool IsPartEquipped(AvatarPart part, UserAvatar avatar) => part.Layer switch
    {
        AvatarLayerType.Background => string.Equals(part.Code, avatar.BackgroundCode, StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Body => string.Equals(part.Code, avatar.BodyCode, StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Face => string.Equals(part.Code, avatar.FaceCode, StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Hair => string.Equals(part.Code, avatar.HairCode, StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Hat => string.Equals(part.Code, avatar.HatCode ?? "hat_none", StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Accessory => string.Equals(part.Code, avatar.AccessoryCode ?? "acc_none", StringComparison.OrdinalIgnoreCase),
        AvatarLayerType.Frame => string.Equals(part.Code, avatar.FrameCode ?? "frame_none", StringComparison.OrdinalIgnoreCase),
        _ => false
    };

    private static AvatarConfigDto ToConfigDto(UserAvatar a) => new(
        a.BackgroundCode,
        a.BodyCode,
        a.FaceCode,
        a.HairCode,
        a.HatCode,
        a.AccessoryCode,
        a.FrameCode);

    private static List<Guid> ParseGuidList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<Guid>();
        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json) ?? new List<Guid>();
        }
        catch
        {
            return new List<Guid>();
        }
    }
}
