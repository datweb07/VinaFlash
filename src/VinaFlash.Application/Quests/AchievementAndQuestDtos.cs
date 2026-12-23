using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Quests;

public sealed record Achievement2Dto(
    Guid Id,
    string Code,
    string Title,
    string Description,
    string IconName,
    AchievementKind Kind,
    RewardRarity Rarity,
    AchievementRuleType RuleType,
    int CurrentValue,
    int NextThreshold,
    MedalTier AchievedTier,
    MedalTier ClaimedTier,
    bool IsUnlocked,
    bool CanClaim,
    int RewardCoins,
    int RewardGems,
    string? RewardItemCode,
    DateTime? UnlockedAtUtc);

public sealed record QuestProgressDto(
    Guid QuestId,
    string Code,
    string Title,
    string Description,
    QuestPeriod Period,
    string PeriodKey,
    int CurrentValue,
    int TargetValue,
    bool IsCompleted,
    bool IsClaimed,
    bool CanClaim,
    int RewardCoins,
    int RewardGems,
    string? RewardItemCode);

public sealed record ClaimRewardResponseDto(
    bool IsAlreadyClaimed,
    string Title,
    int CoinsAwarded,
    int GemsAwarded,
    string? ItemCodeAwarded,
    MedalTier? ClaimedTier,
    WalletDto Wallet);

public interface IAchievementAndQuestService
{
    Task<IReadOnlyList<Achievement2Dto>> GetAchievementsV2Async(Guid userId, CancellationToken ct = default);
    Task<Result<ClaimRewardResponseDto>> ClaimAchievementRewardAsync(Guid userId, Guid achievementId, CancellationToken ct = default);
    Task<IReadOnlyList<QuestProgressDto>> GetQuestsAsync(Guid userId, CancellationToken ct = default);
    Task<Result<ClaimRewardResponseDto>> ClaimQuestRewardAsync(Guid userId, Guid questId, CancellationToken ct = default);
}
