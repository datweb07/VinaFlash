using FluentAssertions;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class EnergyAndPlanRulesTests
{
    private static readonly EnergyRules Rules = EnergyRules.Default;
    private static readonly DateTime Now = new(2026, 12, 26, 5, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Refill_OnlyOnANewDay_KeepsTheExtra_AndNeverGoesBack()
    {
        var day = new DateOnly(2026, 12, 26);
        EnergyMath.Refill(3, day, day, Rules).Should().Be((3, day, 0));
        EnergyMath.Refill(3, day, day.AddDays(1), Rules).Should().Be((30, day.AddDays(1), 27));
        EnergyMath.Refill(42, day, day.AddDays(1), Rules).Should().Be((42, day.AddDays(1), 0));
        EnergyMath.Refill(3, day, day.AddDays(-1), Rules).Should().Be((3, day, 0));
    }

    [Theory]
    [InlineData("Asia/Ho_Chi_Minh", 17)]
    [InlineData("UTC", 0)]
    [InlineData("khong-co-that", 17)]
    [InlineData(null, 17)]
    public void NextRefill_IsLocalMidnight(string? zone, int utcHour)
    {
        var next = EnergyMath.NextRefillUtc(Now, zone, new DateOnly(2026, 12, 26));
        next.Hour.Should().Be(utcHour);
        (next - Now).Should().BePositive().And.BeLessThanOrEqualTo(TimeSpan.FromDays(1));
    }

    [Fact]
    public void Combo_StaysInsideTheLimits()
    {
        var random = new Random(7);
        int total = 0;
        for (int streak = 1; streak <= 400; streak++)
        {
            int won = EnergyMath.RollCombo(Rules, streak, total, random);
            if (streak < EnergyMath.ComboFrom) won.Should().Be(0);
            total += won;
        }

        total.Should().Be(Rules.ComboMaxPerLesson);
        EnergyMath.AcceptCombo(Rules, 999, 2, 0).Should().Be(0);
        EnergyMath.AcceptCombo(Rules, 999, 3, 0).Should().Be(3);
        EnergyMath.AcceptCombo(Rules, 5, 10, 8).Should().Be(2);
        EnergyMath.AcceptCombo(Rules, -5, 10, 0).Should().Be(0);
    }

    [Fact]
    public void BrokenOrSillySettings_NeverLockLearnersOut()
    {
        EnergyRules.Parse("không phải json").Should().Be(EnergyRules.Default);
        EnergyRules.Parse("""{"max":-5,"lessonCost":9999,"practiceReward":-3}""").Should().Match<EnergyRules>(r => r.LessonCost <= r.Max && r.Max >= 1 && r.PracticeReward == 0);
        PlanRules.Default.SellsAny.Should().BeFalse("mặc định app miễn phí hoàn toàn");
    }

    [Fact]
    public void TrustedClock_IgnoresAChangedDeviceClock()
    {
        var mark = new ClockMark(Now, 1_000_000);
        long hourLater = 1_000_000 + 3_600_000;
        TrustedClock.Read(mark, Now.AddHours(1), hourLater).Should().Be(Now.AddHours(1));
        TrustedClock.Read(mark, Now.AddDays(5), hourLater).Should().Be(Now.AddHours(1));
        TrustedClock.Read(mark, Now.AddDays(-5), hourLater).Should().Be(Now.AddHours(1));
        // Khởi động lại rồi chỉnh giờ: mỗi lần tối đa một ngày
        TrustedClock.Read(mark, Now.AddDays(30), 500).Should().Be(Now.AddDays(1));
        TrustedClock.Read(mark, Now.AddDays(-30), 500).Should().Be(Now);
    }

    private static PlanPeriod Period(PlanTier tier, string key = "k") => new() { UserId = Guid.Empty, Tier = tier, IdempotencyKey = key };

    private static List<PlanPeriod> Add(List<PlanPeriod> mine, PlanTier tier, double days, DateTime at, string key)
    {
        mine.AddRange(PlanMath.Add(mine, Period(tier, key), TimeSpan.FromDays(days), at, 49_000, 99_000));
        return mine;
    }

    [Fact]
    public void SameTier_StacksAtTheEnd()
    {
        var mine = Add(Add([], PlanTier.Pro, 30, Now, "a"), PlanTier.Pro, 30, Now.AddDays(10), "b");
        PlanMath.EndOfRun(mine, Now.AddDays(10)).Should().Be(Now.AddDays(60));
    }

    [Fact]
    public void UpgradeToMax_StartsNow_AndTurnsTheRestOfProIntoMaxDays()
    {
        var mine = Add(Add([], PlanTier.Pro, 30, Now, "a"), PlanTier.Max, 30, Now.AddDays(10), "b");
        var at = Now.AddDays(10);
        PlanMath.Current(mine, at)!.Tier.Should().Be(PlanTier.Max);
        // 20 ngày Pro × 49 ÷ 99 = 9,9 ngày Max
        (PlanMath.EndOfRun(mine, at)!.Value - at).TotalDays.Should().BeApproximately(39.9, 0.01);
        mine.Single(p => p.IdempotencyKey == "a").RevokedAtUtc.Should().Be(at);
    }

    [Fact]
    public void ProBoughtDuringMax_WaitsBehindIt()
    {
        var mine = Add(Add([], PlanTier.Max, 30, Now, "a"), PlanTier.Pro, 30, Now, "b");
        PlanMath.Current(mine, Now.AddDays(29))!.Tier.Should().Be(PlanTier.Max);
        PlanMath.Current(mine, Now.AddDays(31))!.Tier.Should().Be(PlanTier.Pro);
        PlanMath.Current(mine, Now.AddDays(61)).Should().BeNull();
    }

    [Fact]
    public void Refund_TakesOnlyTheUnusedPart_AndPullsTheRestForward()
    {
        var mine = Add(Add([], PlanTier.Pro, 30, Now, "a"), PlanTier.Pro, 30, Now, "b");
        var at = Now.AddDays(12);
        PlanMath.Revoke(mine, mine[0], at, "Hoàn tiền").Should().BeApproximately(0.6, 0.001);
        PlanMath.EndOfRun(mine, at).Should().Be(at.AddDays(30));
        PlanMath.Revoke(mine, mine[0], at, "Hoàn tiền").Should().Be(0);
    }

    [Theory]
    [InlineData(2, 12)] // nghỉ 1 hôm
    [InlineData(4, 12)] // nghỉ 3 hôm
    [InlineData(5, 0)]
    [InlineData(1, 0)]
    public void StreakRepair_BeforeStudyingAgain(int daysSince, int expected)
    {
        var today = new DateOnly(2026, 12, 26);
        var stats = new UserProfileStats { CurrentStreak = 12, LastStudyDateLocal = today.AddDays(-daysSince) };
        var plan = StreakRepair.For(stats, today, daysSince == 1 ? 12 : 0);
        (plan?.Streak ?? 0).Should().Be(expected);
        if (plan is not null) plan.Missed.Should().HaveCount(daysSince - 1);
    }

    [Fact]
    public void StreakRepair_AfterStudyingAgain_AddsBothParts_ForAFewDaysOnly()
    {
        var on = new DateOnly(2026, 12, 24);
        var stats = new UserProfileStats { CurrentStreak = 3, LastStudyDateLocal = on.AddDays(2), LostStreak = 20, LostStreakLastDay = on.AddDays(-3), LostStreakOn = on };
        StreakRepair.For(stats, on.AddDays(2), 3)!.Streak.Should().Be(23);
        StreakRepair.For(stats, on.AddDays(4), 3).Should().BeNull();
    }
}
