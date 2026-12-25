using FluentAssertions;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Services;

namespace VinaFlash.Tests.Unit;

public sealed class EconomyAndStreakFreezeTests
{
    private readonly XpStreakCalculator _streakCalculator = new();

    [Fact]
    public void CalculateLessonCoins_PerfectLesson_ShouldIncludeBonus()
    {
        var result = EconomyRewardCalculator.CalculateLessonCoins(
            isPassed: true,
            totalQuestions: 8,
            correctCount: 8,
            coinsAlreadyEarnedToday: 0);

        result.BaseCoins.Should().Be(10);
        result.PerfectBonusCoins.Should().Be(5);
        result.CoinsAwarded.Should().Be(15);
        result.HitDailyCoinCap.Should().BeFalse();
    }

    [Fact]
    public void CalculateLessonCoins_NearDailyCap_ShouldClampToRemainingCap()
    {
        var result = EconomyRewardCalculator.CalculateLessonCoins(
            isPassed: true,
            totalQuestions: 8,
            correctCount: 8,
            coinsAlreadyEarnedToday: 112,
            settings: new EconomyFormulaSettings { LessonPassCoins = 10, PerfectLessonBonusCoins = 5, DailyCoinEarnCap = 120 });

        result.CoinsAwarded.Should().Be(8);
        result.HitDailyCoinCap.Should().BeTrue();
    }

    [Fact]
    public void CalculateLessonCoins_FailedLesson_ShouldAwardZero()
    {
        var result = EconomyRewardCalculator.CalculateLessonCoins(
            isPassed: false,
            totalQuestions: 8,
            correctCount: 3,
            coinsAlreadyEarnedToday: 0);

        result.CoinsAwarded.Should().Be(0);
    }

    [Fact]
    public void EconomyFormulaSettings_FromJsonOrDefault_ShouldParseCustomAndFallbackOnInvalidJson()
    {
        var custom = EconomyFormulaSettings.FromJsonOrDefault("""{"lessonPassCoins":15,"dailyCoinEarnCap":200}""");
        custom.LessonPassCoins.Should().Be(15);
        custom.DailyCoinEarnCap.Should().Be(200);
        custom.PerfectLessonBonusCoins.Should().Be(EconomyFormulaSettings.Default.PerfectLessonBonusCoins);

        var fallback = EconomyFormulaSettings.FromJsonOrDefault("{invalid-json");
        fallback.Should().Be(EconomyFormulaSettings.Default);
    }

    [Fact]
    public void UpdateStreakWithFreeze_MissedExactlyOneDayWithFreeze_ShouldConsumeFreezeAndPreserveStreak()
    {
        var twoDaysAgo = new DateOnly(2026, 12, 20);
        var today = new DateOnly(2026, 12, 22);

        var result = _streakCalculator.UpdateStreakWithFreeze(
            lastStudyDateLocal: twoDaysAgo,
            todayLocal: today,
            currentStreak: 9,
            longestStreak: 9,
            availableStreakFreezes: 1);

        result.StreakFreezeConsumed.Should().BeTrue();
        result.CurrentStreak.Should().Be(10);
        result.LongestStreak.Should().Be(10);
        result.StreakIncremented.Should().BeTrue();
        result.LastStudyDateLocal.Should().Be(today);
    }

    [Fact]
    public void UpdateStreakWithFreeze_MissedExactlyOneDayWithoutFreeze_ShouldResetToOne()
    {
        var twoDaysAgo = new DateOnly(2026, 12, 20);
        var today = new DateOnly(2026, 12, 22);

        var result = _streakCalculator.UpdateStreakWithFreeze(
            lastStudyDateLocal: twoDaysAgo,
            todayLocal: today,
            currentStreak: 9,
            longestStreak: 12,
            availableStreakFreezes: 0);

        result.StreakFreezeConsumed.Should().BeFalse();
        result.CurrentStreak.Should().Be(1);
        result.LongestStreak.Should().Be(12);
    }

    [Fact]
    public void UpdateStreakWithFreeze_MissedTwoOrMoreDays_ShouldNotWasteFreezeAndResetToOne()
    {
        var threeDaysAgo = new DateOnly(2026, 12, 19);
        var today = new DateOnly(2026, 12, 22);

        var result = _streakCalculator.UpdateStreakWithFreeze(
            lastStudyDateLocal: threeDaysAgo,
            todayLocal: today,
            currentStreak: 15,
            longestStreak: 15,
            availableStreakFreezes: 2);

        result.StreakFreezeConsumed.Should().BeFalse();
        result.CurrentStreak.Should().Be(1);
        result.LongestStreak.Should().Be(15);
    }

    [Theory]
    [InlineData(DateTimeKind.Utc)]
    [InlineData(DateTimeKind.Unspecified)]
    public void ResolveLocalDate_TreatsDatabaseTimeAsUtc_OnAnyMachine(DateTimeKind kind)
    {
        // 20:00 UTC đã là 03:00 sáng hôm sau ở Việt Nam; SQLite trả giờ này mà không ghi Kind
        var stored = new DateTime(2026, 12, 24, 20, 0, 0, kind);
        _streakCalculator.ResolveLocalDate(stored, "Asia/Ho_Chi_Minh").Should().Be(new DateOnly(2026, 12, 25));
    }

    [Fact]
    public void UpdateStreakWithFreeze_AcrossTimeZones_ShouldRespectUserLocalMidnight()
    {
        // 2026-12-22 02:30 UTC:
        // - Ở Việt Nam (UTC+7): đã là 09:30 ngày 22/12 -> cách lần học 20/12 đúng 2 ngày -> dùng Freeze
        // - Ở Los Angeles (UTC-8): vẫn là 18:30 ngày 21/12 -> cách lần học 20/12 chỉ 1 ngày -> KHÔNG cần Freeze!
        var utcNow = new DateTime(2026, 12, 22, 2, 30, 0, DateTimeKind.Utc);
        var lastStudy = new DateOnly(2026, 12, 20);

        var vnToday = _streakCalculator.ResolveLocalDate(utcNow, "Asia/Ho_Chi_Minh");
        var vnResult = _streakCalculator.UpdateStreakWithFreeze(lastStudy, vnToday, 5, 5, availableStreakFreezes: 1);

        vnToday.Should().Be(new DateOnly(2026, 12, 22));
        vnResult.StreakFreezeConsumed.Should().BeTrue();
        vnResult.CurrentStreak.Should().Be(6);

        var laToday = _streakCalculator.ResolveLocalDate(utcNow, "America/Los_Angeles");
        var laResult = _streakCalculator.UpdateStreakWithFreeze(lastStudy, laToday, 5, 5, availableStreakFreezes: 1);

        laToday.Should().Be(new DateOnly(2026, 12, 21));
        laResult.StreakFreezeConsumed.Should().BeFalse();
        laResult.CurrentStreak.Should().Be(6);
    }

    [Fact]
    public void PurchaseShopItemRequestValidator_ShouldRejectEmptyIdempotencyKeyAndInvalidQuantity()
    {
        var validator = new PurchaseShopItemRequestValidator();

        var invalid = validator.Validate(new PurchaseShopItemRequest(Guid.Empty, 0, Guid.Empty));
        invalid.IsValid.Should().BeFalse();
        invalid.Errors.Should().HaveCount(3);

        var valid = validator.Validate(new PurchaseShopItemRequest(Guid.NewGuid(), 1, Guid.NewGuid()));
        valid.IsValid.Should().BeTrue();
    }
}
