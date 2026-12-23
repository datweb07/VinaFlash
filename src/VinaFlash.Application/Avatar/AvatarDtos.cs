using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Avatar;

public sealed record AvatarPartDto(
    Guid Id,
    string Code,
    string Name,
    AvatarLayerType Layer,
    string AssetKey,
    string PrimaryColorHex,
    string SecondaryColorHex,
    AvatarUnlockSource UnlockSource,
    string? ShopItemCode,
    bool IsUnlocked,
    bool IsEquipped);

public sealed record AvatarConfigDto(
    string BackgroundCode,
    string BodyCode,
    string FaceCode,
    string HairCode,
    string? HatCode,
    string? AccessoryCode,
    string? FrameCode);

public sealed record ProfileTitleDto(
    string Code,
    string Name,
    string Description,
    AvatarUnlockSource UnlockSource,
    bool IsUnlocked,
    bool IsSelected);

public sealed record ShowcasedBadgeDto(
    Guid AchievementId,
    string Code,
    string Title,
    string IconName);

public sealed record CharacterProfileDto(
    Guid UserId,
    string DisplayName,
    string Username,
    string FriendCode,
    DateTime JoinedAtUtc,
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int CompletedLessonsCount,
    string EstimatedCefrBand,
    string? SelectedTitleCode,
    string? SelectedTitleName,
    ProfileVisibility Visibility,
    AvatarConfigDto Avatar,
    IReadOnlyList<ShowcasedBadgeDto> ShowcasedBadges);

public sealed record AvatarWardrobeDto(
    AvatarConfigDto Equipped,
    IReadOnlyList<AvatarPartDto> Parts,
    IReadOnlyList<ProfileTitleDto> Titles,
    IReadOnlyList<ShowcasedBadgeDto> UnlockedBadges,
    IReadOnlyList<Guid> ShowcasedBadgeIds);

public sealed record UpdateAvatarRequest(
    string BackgroundCode,
    string BodyCode,
    string FaceCode,
    string HairCode,
    string? HatCode,
    string? AccessoryCode,
    string? FrameCode);

public sealed record UpdateProfileCustomizationRequest(
    string DisplayName,
    string Username,
    string? SelectedTitleCode,
    IReadOnlyList<Guid> ShowcasedAchievementIds);

public interface IAvatarProfileService
{
    Task<CharacterProfileDto> GetMyProfileAsync(Guid userId, CancellationToken ct = default);
    Task<AvatarWardrobeDto> GetWardrobeAsync(Guid userId, CancellationToken ct = default);
    Task<Result<AvatarConfigDto>> UpdateAvatarAsync(Guid userId, UpdateAvatarRequest request, CancellationToken ct = default);
    Task<Result<CharacterProfileDto>> UpdateProfileCustomizationAsync(Guid userId, UpdateProfileCustomizationRequest request, CancellationToken ct = default);
}
