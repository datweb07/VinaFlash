using FluentAssertions;
using VinaFlash.Application.Quests;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class AchievementRuleEngineTests
{
    [Fact]
    public void AchievementRuleType_ShouldPreserveLegacyEnumNumbers()
    {
        ((int)AchievementRuleType.LessonsCompleted).Should().Be(0);
        ((int)AchievementRuleType.TotalXp).Should().Be(1);
        ((int)AchievementRuleType.StreakDays).Should().Be(2);
        ((int)AchievementRuleType.PerfectLessons).Should().Be(3);
        ((int)AchievementRuleType.CardsReviewed).Should().Be(4);
        ((int)AchievementRuleType.ConsecutivePerfectLessons).Should().Be(5);
    }

    [Fact]
    public void EvaluateChanges_BadgeAndMedal_ShouldBeIdempotentAndUpgradeTiers()
    {
        var badge = new Achievement
        {
            Id = Guid.NewGuid(),
            Code = "BADGE_PERFECT_STREAK_3",
            Title = "Chuỗi 3 bài hoàn hảo",
            Kind = AchievementKind.Badge,
            RuleType = AchievementRuleType.ConsecutivePerfectLessons,
            Threshold = 3,
            IsActive = true
        };

        var medal = new Achievement
        {
            Id = Guid.NewGuid(),
            Code = "MEDAL_PRACTICE_MASTER",
            Title = "Huân chương Chăm Luyện",
            Kind = AchievementKind.Medal,
            RuleType = AchievementRuleType.PracticeSessionsCompleted,
            Threshold = 3,
            BronzeThreshold = 3,
            SilverThreshold = 10,
            GoldThreshold = 25,
            DiamondThreshold = 50,
            IsActive = true
        };

        var existing = new Dictionary<Guid, UserAchievement>();
        var metrics1 = new UserAchievementMetrics(0, 0, 0, 0, 0, ConsecutivePerfectLessons: 3, 0, PracticeSessionsCompleted: 4, 0, 0);

        // Lần 1: mở khóa Badge + Medal bậc Đồng
        var changes1 = AchievementRuleEngine.EvaluateChanges([badge, medal], existing, metrics1);
        changes1.Should().HaveCount(2);
        changes1.Single(c => c.Achievement.Id == badge.Id).NewTier.Should().Be(MedalTier.Bronze);
        changes1.Single(c => c.Achievement.Id == medal.Id).NewTier.Should().Be(MedalTier.Bronze);

        // Lưu trạng thái đã mở khóa
        foreach (var c in changes1)
        {
            existing[c.Achievement.Id] = new UserAchievement
            {
                AchievementId = c.Achievement.Id,
                AchievedTier = c.NewTier,
                ClaimedTier = MedalTier.None
            };
        }

        // Lần 2 chạy lại đúng chỉ số cũ -> KHÔNG trao lại (idempotent 100%)
        var changes2 = AchievementRuleEngine.EvaluateChanges([badge, medal], existing, metrics1);
        changes2.Should().BeEmpty();

        // Lần 3: tăng lên 12 phiên luyện tập -> Medal lên bậc Bạc, Badge không thay đổi
        var metrics3 = metrics1 with { PracticeSessionsCompleted = 12 };
        var changes3 = AchievementRuleEngine.EvaluateChanges([badge, medal], existing, metrics3);
        changes3.Should().HaveCount(1);
        changes3[0].Achievement.Id.Should().Be(medal.Id);
        changes3[0].PreviousTier.Should().Be(MedalTier.Bronze);
        changes3[0].NewTier.Should().Be(MedalTier.Silver);
        changes3[0].IsFirstUnlock.Should().BeFalse();
    }

    [Fact]
    public void CanClaimAchievement_ShouldBeTrueOnlyWhenAchievedTierExceedsClaimedTier()
    {
        var ua = new UserAchievement
        {
            AchievedTier = MedalTier.Bronze,
            ClaimedTier = MedalTier.None,
            IsRewardClaimed = false
        };

        AchievementRuleEngine.CanClaimAchievement(ua).Should().BeTrue();

        ua.ClaimedTier = MedalTier.Bronze;
        ua.IsRewardClaimed = true;
        AchievementRuleEngine.CanClaimAchievement(ua).Should().BeFalse();

        // Khi Huân chương lên bậc Bạc -> có thể bấm Claim phần thưởng bậc Bạc 1 lần nữa
        ua.AchievedTier = MedalTier.Silver;
        AchievementRuleEngine.CanClaimAchievement(ua).Should().BeTrue();
    }

    [Fact]
    public void ResolvePeriodKey_ShouldFormatDailyWeeklyIsoAndMonthly()
    {
        var date = new DateOnly(2026, 12, 23);

        AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Daily, date).Should().Be("2026-12-23");
        AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Weekly, date).Should().StartWith("2026-W");
        AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Monthly, date).Should().Be("2026-12");
    }
}
