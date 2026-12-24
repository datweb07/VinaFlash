using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Events;

public sealed record SeasonalThemeConfigDto(
    string EventCode,
    string BannerTitle,
    string BannerSubtitle,
    string AccentHexLight,
    string AccentHexDark,
    string SurfaceTintHexLight,
    string SurfaceTintHexDark,
    string MascotHatKey,
    string SoundThemeKey)
{
    /// <summary>
    /// Bản dự phòng offline chuẩn WCAG AA khi không có sự kiện hoặc mất mạng.
    /// </summary>
    public static SeasonalThemeConfigDto OfflineFallback => new(
        EventCode: "default",
        BannerTitle: "Học tiếng Anh mỗi ngày cùng VinaFlash",
        BannerSubtitle: "Chế độ ngoại tuyến - tiến độ của bạn sẽ được đồng bộ khi có mạng.",
        AccentHexLight: "#0B7A4B",
        AccentHexDark: "#58CC02",
        SurfaceTintHexLight: "#EAF8F0",
        SurfaceTintHexDark: "#1B2E24",
        MascotHatKey: "none",
        SoundThemeKey: "default");
}

public sealed record EventTaskDto(
    Guid TaskId,
    string Code,
    string Title,
    string Description,
    EventTaskRuleType RuleType,
    int CurrentValue,
    int TargetValue,
    int CurrencyReward,
    bool IsCompleted,
    bool IsClaimed);

public sealed record EventRewardTierDto(
    Guid TierId,
    int TierOrder,
    int RequiredCurrency,
    string Title,
    EventRewardKind RewardKind,
    int RewardAmount,
    string? RewardItemCode,
    bool IsUnlocked,
    bool IsClaimed);

public sealed record EventShopItemDto(
    Guid ShopItemId,
    string Code,
    string Name,
    string Description,
    int CostEventCurrency,
    int? MaxPurchasesPerUser,
    int PurchasedCount,
    bool CanPurchase,
    EventRewardKind RewardKind,
    int RewardAmount,
    string? RewardItemCode);

public sealed record SeasonalEventSummaryDto(
    Guid EventId,
    string Code,
    string Name,
    string Description,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string TimeZoneId,
    int Priority,
    SeasonalEventStatus Status,
    bool IsEmergencyDisabled,
    string CurrencyCode,
    string CurrencyName,
    string CurrencyEmoji,
    int EarnedCurrencyTotal,
    int CurrentCurrencyBalance,
    SeasonalThemeConfigDto Theme);

public sealed record EventDailyGiftDto(
    int Step,
    int RequiredLessons,
    int CurrencyReward,
    bool IsClaimed,
    bool CanClaim);

public sealed record SeasonalEventDetailDto(
    SeasonalEventSummaryDto Summary,
    IReadOnlyList<EventTaskDto> Tasks,
    IReadOnlyList<EventRewardTierDto> RewardTiers,
    IReadOnlyList<EventShopItemDto> ShopItems,
    IReadOnlyList<EventDailyGiftDto>? DailyGifts = null,
    int LessonsToday = 0,
    DateTime? DayEndsAtUtc = null,
    DateTime? ClaimEndsAtUtc = null);

public sealed record ActiveEventsOverviewDto(
    SeasonalThemeConfigDto PrimaryTheme,
    IReadOnlyList<SeasonalEventSummaryDto> ActiveEvents,
    IReadOnlyList<SeasonalEventDetailDto>? Details = null);

public sealed record ClaimEventRewardResponseDto(
    bool IsAlreadyClaimed,
    string Title,
    int EventCurrencyAwarded,
    int CoinsAwarded,
    int GemsAwarded,
    string? ItemCodeAwarded,
    int NewEventCurrencyBalance,
    WalletDto Wallet);

public sealed record PurchaseEventShopItemRequest(
    Guid EventShopItemId,
    string IdempotencyKey);

public sealed record PurchaseEventShopItemResponseDto(
    bool IsAlreadyProcessed,
    string ItemName,
    int NewEventCurrencyBalance,
    int CoinsAwarded,
    int GemsAwarded,
    string? ItemCodeAwarded,
    WalletDto Wallet);

public sealed record AdminUpsertSeasonalEventRequest(
    string Code,
    string Name,
    string Description,
    DateTime StartsAtUtc,
    DateTime EndsAtUtc,
    string TimeZoneId,
    int Priority,
    SeasonalEventStatus Status,
    string CurrencyCode,
    string CurrencyName,
    string CurrencyEmoji,
    string BannerTitle,
    string BannerSubtitle,
    string AccentHexLight,
    string AccentHexDark,
    string SurfaceTintHexLight,
    string SurfaceTintHexDark,
    string MascotHatKey,
    string SoundThemeKey,
    IReadOnlyList<AdminEventTaskInput>? Tasks = null,
    IReadOnlyList<AdminEventTierInput>? RewardTiers = null,
    IReadOnlyList<AdminEventDailyGiftInput>? DailyGifts = null,
    IReadOnlyList<AdminEventShopItemInput>? ShopItems = null);

public sealed record AdminEventTaskInput(
    string Code, string Title, string Description, EventTaskRuleType RuleType, int TargetValue, int CurrencyReward);

public sealed record AdminEventTierInput(
    int TierOrder, int RequiredCurrency, string Title, EventRewardKind RewardKind, int RewardAmount, string? RewardItemCode);

public sealed record AdminEventDailyGiftInput(int Step, int RequiredLessons, int CurrencyReward);

public sealed record AdminEventShopItemInput(
    string Code, string Name, string Description, int CostEventCurrency, int? MaxPurchasesPerUser,
    EventRewardKind RewardKind, int RewardAmount, string? RewardItemCode);

/// <summary>Toàn bộ cấu hình một sự kiện, dùng cho form sửa và nhân bản.</summary>
public sealed record AdminEventConfigDto(
    Guid EventId,
    bool IsRunning,
    AdminUpsertSeasonalEventRequest Config);

public sealed record AdminRewardOptionDto(EventRewardKind Kind, string Code, string Name);

public sealed record VietnameseHolidayTemplateDto(
    string SuggestedCode,
    string Name,
    string SuggestedDateNote,
    string CurrencyCode,
    string CurrencyName,
    string CurrencyEmoji,
    SeasonalThemeConfigDto Theme);

public interface ISeasonalEventService
{
    Task<ActiveEventsOverviewDto> GetActiveEventsAsync(Guid currentUserId, CancellationToken ct = default);
    Task<Result<SeasonalEventDetailDto>> GetEventDetailAsync(Guid currentUserId, Guid eventId, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimTaskAsync(Guid currentUserId, Guid eventId, Guid taskId, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimTierAsync(Guid currentUserId, Guid eventId, int tierOrder, CancellationToken ct = default);
    Task<Result<PurchaseEventShopItemResponseDto>> PurchaseEventShopItemAsync(Guid currentUserId, Guid eventId, PurchaseEventShopItemRequest request, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimDailyGiftAsync(Guid currentUserId, Guid eventId, int step, CancellationToken ct = default);
    Task<Result<AdminEventConfigDto>> AdminGetEventAsync(Guid eventId, CancellationToken ct = default);
    Task<IReadOnlyList<AdminRewardOptionDto>> AdminListRewardOptionsAsync(CancellationToken ct = default);

    /// <returns>Số vật phẩm sự kiện rơi ra từ lần học này.</returns>
    Task<int> RecordActivityForActiveEventsAsync(
        Guid userId,
        int lessonsDelta = 0,
        int xpDelta = 0,
        int perfectLessonsDelta = 0,
        int speakingDelta = 0,
        int practiceSessionsDelta = 0,
        CancellationToken ct = default);

    // Admin endpoints
    Task<IReadOnlyList<SeasonalEventSummaryDto>> AdminListAllEventsAsync(CancellationToken ct = default);
    Task<Result<SeasonalEventSummaryDto>> AdminUpsertEventAsync(Guid? eventId, AdminUpsertSeasonalEventRequest request, CancellationToken ct = default);
    Task<Result<bool>> AdminSetEmergencyDisableAsync(Guid eventId, bool disabled, CancellationToken ct = default);
}
