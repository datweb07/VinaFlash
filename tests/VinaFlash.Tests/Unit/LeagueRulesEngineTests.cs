using FluentAssertions;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class LeagueRulesEngineTests
{
    [Fact]
    public void RankEligibleMembers_WhenTiedOnXp_ShouldRankEarlierAchieverHigher()
    {
        var t1 = new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);
        var t2 = t1.AddMinutes(10);

        var lateAchiever = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 150, t2, t1, false);
        var earlyAchiever = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 150, t1, t2, false);
        var lowerXp = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 120, t1, t1, false);

        var ranked = LeagueRulesEngine.RankEligibleMembers([lowerXp, lateAchiever, earlyAchiever]);

        ranked.Should().HaveCount(3);
        ranked[0].UserId.Should().Be(earlyAchiever.UserId);
        ranked[1].UserId.Should().Be(lateAchiever.UserId);
        ranked[2].UserId.Should().Be(lowerXp.UserId);
    }

    [Fact]
    public void SettleGroup_30MemberSilverGroup_ShouldPromoteTop7AndDemoteBottom5()
    {
        var baseTime = new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc);
        var members = Enumerable.Range(1, 30)
            .Select(i => new LeagueRulesEngine.MemberStandingInput(
                Guid.NewGuid(), Guid.NewGuid(), WeeklyXp: (31 - i) * 10, baseTime.AddMinutes(i), baseTime, false))
            .ToList();

        var settled = LeagueRulesEngine.SettleGroup(LeagueTier.Silver, members);

        settled.Count(s => s.Outcome == LeagueOutcome.Promoted && s.NextTier == LeagueTier.Gold).Should().Be(7);
        settled.Count(s => s.Outcome == LeagueOutcome.Demoted && s.NextTier == LeagueTier.Bronze).Should().Be(5);
        settled.Count(s => s.Outcome == LeagueOutcome.Stayed && s.NextTier == LeagueTier.Silver).Should().Be(18);

        // Top 1 nhận 100 Xu + 15 Kim cương
        var first = settled.First(s => s.FinalRank == 1);
        first.RewardCoins.Should().Be(100);
        first.RewardGems.Should().Be(15);
    }

    [Fact]
    public void SettleGroup_BronzeNeverDemotes_DiamondNeverPromotes_AndDisqualifiedGetsZeroReward()
    {
        var now = DateTime.UtcNow;
        var dqMember = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 9999, now, now, IsDisqualified: true);
        var legit1 = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 200, now, now, false);
        var legit2 = new LeagueRulesEngine.MemberStandingInput(Guid.NewGuid(), Guid.NewGuid(), 100, now, now, false);

        var bronzeSettled = LeagueRulesEngine.SettleGroup(LeagueTier.Bronze, [dqMember, legit1, legit2]);
        bronzeSettled.Should().NotContain(s => s.Outcome == LeagueOutcome.Demoted);

        var dqResult = bronzeSettled.First(s => s.UserId == dqMember.UserId);
        dqResult.Outcome.Should().Be(LeagueOutcome.Disqualified);
        dqResult.FinalRank.Should().BeNull();
        dqResult.RewardCoins.Should().Be(0);
        dqResult.RewardGems.Should().Be(0);

        // Người hợp lệ #1 lên hạng 1 thật sự
        bronzeSettled.First(s => s.UserId == legit1.UserId).FinalRank.Should().Be(1);

        var diamondSettled = LeagueRulesEngine.SettleGroup(LeagueTier.Diamond, [legit1, legit2]);
        diamondSettled.Should().NotContain(s => s.Outcome == LeagueOutcome.Promoted);
    }

    [Fact]
    public void DetectXpPerHourAnomaly_ShouldFlagOnlyAboveThreshold()
    {
        LeagueRulesEngine.DetectXpPerHourAnomaly(250, 300).IsAnomaly.Should().BeFalse();
        LeagueRulesEngine.DetectXpPerHourAnomaly(300, 300).IsAnomaly.Should().BeFalse();

        var flagged = LeagueRulesEngine.DetectXpPerHourAnomaly(350, 300);
        flagged.IsAnomaly.Should().BeTrue();
        flagged.Reason.Should().Contain("350 XP");
    }
}
