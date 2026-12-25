using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.League;

public sealed record LeagueStandingEntryDto(
    int Rank,
    Guid UserId,
    string DisplayName,
    string Username,
    int WeeklyXp,
    bool IsCurrentUser,
    string Zone,
    bool IsDisqualified)
{
    /// <summary>Ảnh đại diện; null khi máy chủ chưa gửi trường này.</summary>
    public AvatarConfigDto? Avatar { get; init; }
}

public sealed record PendingLeagueRewardDto(
    Guid LeagueMemberId,
    string WeekKey,
    LeagueTier Tier,
    LeagueTier NextTier,
    int FinalRank,
    LeagueOutcome Outcome,
    int RewardCoins,
    int RewardGems);

public sealed record LeagueOverviewDto(
    Guid SeasonId,
    string WeekKey,
    LeagueTier Tier,
    string TierNameVi,
    int GroupNumber,
    DateTime EndsAtUtc,
    int PromotionCutoffRank,
    int DemotionStartRank,
    int MyRank,
    int MyWeeklyXp,
    bool IsMyAccountDisqualified,
    PendingLeagueRewardDto? PendingReward,
    IReadOnlyList<LeagueStandingEntryDto> Standings);

public sealed record ClaimLeagueRewardResponseDto(
    bool IsAlreadyClaimed,
    string WeekKey,
    int FinalRank,
    LeagueOutcome Outcome,
    LeagueTier NextTier,
    int CoinsAwarded,
    int GemsAwarded,
    WalletDto Wallet);

public sealed record LeagueSettlementSummaryDto(
    string WeekKey,
    bool AlreadyFinalized,
    int GroupsProcessed,
    int MembersFinalized,
    int PromotedCount,
    int DemotedCount);

public sealed record ScopedLeaderboardEntryDto(
    int Rank,
    Guid UserId,
    string DisplayName,
    string Username,
    int Xp,
    int? CurrentStreak,
    bool IsCurrentUser);

public sealed record ScopedLeaderboardDto(
    LeaderboardScope Scope,
    string PeriodLabel,
    IReadOnlyList<ScopedLeaderboardEntryDto> Entries);

public sealed record XpAnomalyFlagDto(
    Guid FlagId,
    Guid UserId,
    string DisplayName,
    string Username,
    string WeekKey,
    int XpInWindow,
    int ThresholdXpPerHour,
    string Reason,
    AnomalyFlagStatus Status,
    DateTime CreatedAtUtc);

public interface ILeagueService
{
    Task<LeagueOverviewDto> GetMyLeagueOverviewAsync(Guid currentUserId, CancellationToken ct = default);
    Task<Result<ClaimLeagueRewardResponseDto>> ClaimLastSeasonRewardAsync(Guid currentUserId, Guid leagueMemberId, CancellationToken ct = default);
    Task<ScopedLeaderboardDto> GetScopedLeaderboardAsync(Guid currentUserId, LeaderboardScope scope, int limit = 50, CancellationToken ct = default);

    Task RecordWeeklyXpAndCheckAnomalyAsync(Guid userId, int xpEarned, CancellationToken ct = default);
    Task<LeagueSettlementSummaryDto> SettleWeekIdempotentAsync(string weekKey, CancellationToken ct = default);
    Task<IReadOnlyList<LeagueSettlementSummaryDto>> SettleAllEndedSeasonsAsync(CancellationToken ct = default);

    // Admin anti-cheat
    Task<IReadOnlyList<XpAnomalyFlagDto>> AdminGetAnomalyFlagsAsync(AnomalyFlagStatus? status = null, CancellationToken ct = default);
    Task<Result<bool>> AdminReviewAnomalyFlagAsync(Guid adminUserId, Guid flagId, bool confirmDisqualify, CancellationToken ct = default);
}
