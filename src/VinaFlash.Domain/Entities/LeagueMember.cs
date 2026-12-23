using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Thành viên tham gia một bảng đấu tuần.
/// Unique Index (LeagueSeasonId, UserId) để mỗi người chỉ thuộc đúng 1 bảng đấu mỗi tuần.
/// </summary>
public sealed class LeagueMember : BaseEntity
{
    public Guid LeagueSeasonId { get; set; }
    public Guid LeagueGroupId { get; set; }
    public Guid UserId { get; set; }
    public LeagueTier Tier { get; set; } = LeagueTier.Bronze;

    public int WeeklyXp { get; set; }

    /// <summary>
    /// Thời điểm đạt mốc WeeklyXp hiện tại — dùng để phân định hòa điểm công bằng (ai đạt trước xếp trên).
    /// </summary>
    public DateTime? LastXpEarnedAtUtc { get; set; }

    public bool IsDisqualified { get; set; }
    public int? FinalRank { get; set; }
    public LeagueOutcome Outcome { get; set; } = LeagueOutcome.Pending;
    public LeagueTier? NextTier { get; set; }

    public int RewardCoins { get; set; }
    public int RewardGems { get; set; }
    public bool RewardClaimed { get; set; }
    public DateTime? RewardClaimedAtUtc { get; set; }

    public LeagueGroup? Group { get; set; }
}
