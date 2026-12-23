using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.League;

/// <summary>
/// Thuật toán League 2.0 thuần Application (0 dependency DB/UI):
/// - Xếp hạng nhóm ~30 người cùng hạng có phân định hòa điểm xác định (đạt XP trước xếp trên).
/// - Tính vùng thăng hạng / trụ hạng / giáng hạng và thưởng cuối tuần.
/// - Phát hiện bất thường XP/giờ chống farm/cheat.
/// </summary>
public static class LeagueRulesEngine
{
    public const int MaxGroupSize = 30;
    public const int DefaultMaxXpPerHour = 300;
    public const string MaxXpPerHourSettingKey = "league.maxXpPerHour";

    public sealed record MemberStandingInput(
        Guid MemberId,
        Guid UserId,
        int WeeklyXp,
        DateTime? LastXpEarnedAtUtc,
        DateTime JoinedAtUtc,
        bool IsDisqualified);

    public sealed record MemberSettlementResult(
        Guid MemberId,
        Guid UserId,
        int? FinalRank,
        LeagueOutcome Outcome,
        LeagueTier NextTier,
        int RewardCoins,
        int RewardGems);

    public static string GetTierNameVi(LeagueTier tier) => tier switch
    {
        LeagueTier.Bronze => "Hạng Đồng",
        LeagueTier.Silver => "Hạng Bạc",
        LeagueTier.Gold => "Hạng Vàng",
        LeagueTier.Platinum => "Hạng Bạch kim",
        LeagueTier.Diamond => "Hạng Kim cương",
        _ => "Hạng Đồng"
    };

    /// <summary>
    /// Sắp xếp thành viên hợp lệ theo:
    /// 1) WeeklyXp giảm dần
    /// 2) LastXpEarnedAtUtc tăng dần (hòa điểm -> ai đạt điểm đó SỚM HƠN xếp trên)
    /// 3) JoinedAtUtc tăng dần
    /// 4) UserId tăng dần (100% deterministic)
    /// </summary>
    public static IReadOnlyList<MemberStandingInput> RankEligibleMembers(IEnumerable<MemberStandingInput> members)
    {
        return members
            .Where(m => !m.IsDisqualified)
            .OrderByDescending(m => m.WeeklyXp)
            .ThenBy(m => m.LastXpEarnedAtUtc ?? DateTime.MaxValue)
            .ThenBy(m => m.JoinedAtUtc)
            .ThenBy(m => m.UserId)
            .ToList();
    }

    /// <summary>
    /// Tính số lượng thăng hạng & giáng hạng theo kích thước bảng đấu (tối đa 30 người).
    /// - Bảng 30 người: Top 7 thăng hạng, Bottom 5 giáng hạng.
    /// - Hạng Đồng không giáng hạng; Hạng Kim cương không thăng hạng.
    /// </summary>
    public static (int PromotionCount, int DemotionCount) ComputeZoneCounts(LeagueTier tier, int eligibleCount)
    {
        if (eligibleCount <= 1) return (0, 0);

        int promo = tier == LeagueTier.Diamond
            ? 0
            : eligibleCount >= 20 ? 7
            : eligibleCount >= 10 ? 3
            : eligibleCount >= 4 ? 2
            : 1;

        int demo = tier == LeagueTier.Bronze
            ? 0
            : eligibleCount >= 20 ? 5
            : eligibleCount >= 10 ? 2
            : eligibleCount >= 6 ? 1
            : 0;

        // Đảm bảo vùng thăng và vùng giáng không bao giờ chồng lấn nhau
        if (promo + demo >= eligibleCount)
        {
            demo = Math.Max(0, eligibleCount - promo - 1);
        }

        return (promo, demo);
    }

    public static string GetZoneLabel(LeagueTier tier, int rank, int eligibleCount, bool isDisqualified)
    {
        if (isDisqualified) return "Disqualified";
        var (promo, demo) = ComputeZoneCounts(tier, eligibleCount);
        if (promo > 0 && rank <= promo) return "Promotion";
        if (demo > 0 && rank > eligibleCount - demo) return "Demotion";
        return "Safe";
    }

    /// <summary>
    /// Chốt kết quả cho 1 bảng đấu (pure function, idempotent).
    /// </summary>
    public static IReadOnlyList<MemberSettlementResult> SettleGroup(
        LeagueTier tier,
        IEnumerable<MemberStandingInput> members)
    {
        var all = members.ToList();
        var ranked = RankEligibleMembers(all);
        var (promoCount, demoCount) = ComputeZoneCounts(tier, ranked.Count);

        var results = new List<MemberSettlementResult>(all.Count);

        for (int i = 0; i < ranked.Count; i++)
        {
            int rank = i + 1;
            var m = ranked[i];

            LeagueOutcome outcome;
            LeagueTier nextTier = tier;

            // Yêu cầu có ít nhất > 0 XP mới được thăng hạng
            if (promoCount > 0 && rank <= promoCount && m.WeeklyXp > 0)
            {
                outcome = LeagueOutcome.Promoted;
                nextTier = (LeagueTier)Math.Min((int)LeagueTier.Diamond, (int)tier + 1);
            }
            else if (demoCount > 0 && rank > ranked.Count - demoCount)
            {
                outcome = LeagueOutcome.Demoted;
                nextTier = (LeagueTier)Math.Max((int)LeagueTier.Bronze, (int)tier - 1);
            }
            else
            {
                outcome = LeagueOutcome.Stayed;
            }

            var (coins, gems) = ComputeWeeklyReward(rank, outcome, m.WeeklyXp);
            results.Add(new MemberSettlementResult(m.MemberId, m.UserId, rank, outcome, nextTier, coins, gems));
        }

        // Thành viên vi phạm bị loại khỏi bảng đấu -> không thưởng, giáng 1 bậc (nếu > Đồng)
        foreach (var dq in all.Where(m => m.IsDisqualified))
        {
            var nextTier = (LeagueTier)Math.Max((int)LeagueTier.Bronze, (int)tier - 1);
            results.Add(new MemberSettlementResult(
                dq.MemberId, dq.UserId, FinalRank: null, LeagueOutcome.Disqualified, nextTier, 0, 0));
        }

        return results;
    }

    public static (int Coins, int Gems) ComputeWeeklyReward(int rank, LeagueOutcome outcome, int weeklyXp)
    {
        if (weeklyXp <= 0 || outcome == LeagueOutcome.Disqualified) return (0, 0);

        return rank switch
        {
            1 => (100, 15),
            2 => (70, 10),
            3 => (50, 5),
            _ when outcome == LeagueOutcome.Promoted => (25, 2),
            _ when outcome == LeagueOutcome.Stayed => (10, 0),
            _ => (0, 0)
        };
    }

    /// <summary>
    /// Kiểm tra bất thường tốc độ kiếm XP/giờ để đánh dấu chờ Admin xem xét.
    /// </summary>
    public static (bool IsAnomaly, string? Reason) DetectXpPerHourAnomaly(
        int xpEarnedInLastHour,
        int thresholdXpPerHour = DefaultMaxXpPerHour)
    {
        int safeThreshold = Math.Max(60, thresholdXpPerHour);
        if (xpEarnedInLastHour > safeThreshold)
        {
            return (true, $"Kiếm {xpEarnedInLastHour} XP trong 60 phút gần nhất (vượt ngưỡng {safeThreshold} XP/giờ).");
        }

        return (false, null);
    }
}
