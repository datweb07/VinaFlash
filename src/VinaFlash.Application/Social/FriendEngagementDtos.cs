using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Social;

public sealed record GiftCatalogItemDto(
    string GiftCode,
    string Name,
    string Description,
    int CostCoins,
    GiftRewardKind RewardKind,
    int RewardAmount,
    int OwnedInInventory);

public sealed record SendGiftRequest(
    Guid ReceiverUserId,
    string GiftCode,
    string PresetMessageCode,
    string IdempotencyKey,
    bool UseInventoryIfAvailable = true);

public sealed record GiftInboxItemDto(
    Guid GiftId,
    Guid SenderUserId,
    string SenderDisplayName,
    string SenderUsername,
    string GiftCode,
    string GiftName,
    GiftRewardKind RewardKind,
    int RewardAmount,
    string MessageText,
    GiftStatus Status,
    DateTime SentAtUtc,
    DateTime ExpiresAtUtc,
    DateTime? OpenedAtUtc)
{
    /// <summary>Ảnh đại diện; null khi máy chủ chưa gửi trường này.</summary>
    public AvatarConfigDto? SenderAvatar { get; init; }
}

public sealed record OpenGiftResponseDto(
    Guid GiftId,
    bool IsAlreadyOpened,
    string GiftName,
    GiftRewardKind RewardKind,
    int RewardAmount,
    WalletDto Wallet);

public sealed record FriendStreakDto(
    Guid FriendUserId,
    string FriendDisplayName,
    string FriendUsername,
    int EffectiveStreak,
    int LongestStreak,
    bool IStudiedToday,
    bool FriendStudiedToday,
    bool IsAtRisk,
    bool IsBroken,
    bool CanNudgeNow,
    string StatusMessage)
{
    /// <summary>Ảnh đại diện; null khi máy chủ chưa gửi trường này.</summary>
    public AvatarConfigDto? Avatar { get; init; }
}

public sealed record NudgeFriendResponseDto(
    Guid FriendUserId,
    string Message,
    DateTime NextNudgeAvailableAtUtc);

public sealed record FriendsQuestDto(
    Guid QuestId,
    string WeekKey,
    Guid PartnerUserId,
    string PartnerDisplayName,
    string PartnerUsername,
    string Title,
    int TargetXp,
    int MyXp,
    int PartnerXp,
    int CombinedXp,
    int RewardCoins,
    int RewardGems,
    bool IsCompleted,
    bool IsClaimed)
{
    /// <summary>Ảnh đại diện; null khi máy chủ chưa gửi trường này.</summary>
    public AvatarConfigDto? PartnerAvatar { get; init; }
}

public sealed record ClaimFriendsQuestResponseDto(
    Guid QuestId,
    bool IsAlreadyClaimed,
    int CoinsAwarded,
    int GemsAwarded,
    WalletDto Wallet);

public interface IFriendEngagementService
{
    Task<IReadOnlyList<GiftCatalogItemDto>> GetGiftCatalogAsync(Guid currentUserId, CancellationToken ct = default);
    Task<IReadOnlyList<GiftInboxItemDto>> GetGiftInboxAsync(Guid currentUserId, CancellationToken ct = default);
    Task<Result<GiftInboxItemDto>> SendGiftAsync(Guid currentUserId, SendGiftRequest request, CancellationToken ct = default);
    Task<Result<OpenGiftResponseDto>> OpenGiftAsync(Guid currentUserId, Guid giftId, CancellationToken ct = default);

    Task<IReadOnlyList<FriendStreakDto>> GetFriendStreaksAsync(Guid currentUserId, CancellationToken ct = default);
    Task<Result<NudgeFriendResponseDto>> NudgeFriendAsync(Guid currentUserId, Guid friendUserId, CancellationToken ct = default);
    Task RecordStudyForFriendStreaksAndQuestsAsync(Guid userId, DateOnly userLocalDate, int xpEarned, CancellationToken ct = default);

    Task<IReadOnlyList<FriendsQuestDto>> GetActiveFriendsQuestsAsync(Guid currentUserId, CancellationToken ct = default);
    Task<Result<FriendsQuestDto>> StartOrGetWeeklyQuestAsync(Guid currentUserId, Guid friendUserId, CancellationToken ct = default);
    Task<Result<ClaimFriendsQuestResponseDto>> ClaimFriendsQuestAsync(Guid currentUserId, Guid questId, CancellationToken ct = default);
}
