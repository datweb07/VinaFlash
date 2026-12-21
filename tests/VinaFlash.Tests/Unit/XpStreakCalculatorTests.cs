using FluentAssertions;
using VinaFlash.Application.Services;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class XpStreakCalculatorTests
{
    private readonly XpStreakCalculator _sut = new();

    [Fact]
    public void CalculateLessonXp_PerfectScore_ShouldInclude20PercentBonus()
    {
        var result = _sut.CalculateLessonXp(baseXpReward: 20, totalQuestions: 8, correctCount: 8, xpAlreadyEarnedForLessonToday: 0);

        result.IsPassed.Should().BeTrue();
        result.AccuracyPercent.Should().Be(100.0);
        result.XpAwarded.Should().Be(24); // 20 + 4 bonus
        result.HitDailyLessonCap.Should().BeFalse();
    }

    [Fact]
    public void CalculateLessonXp_BelowPassThreshold_ShouldAwardZeroXp()
    {
        var result = _sut.CalculateLessonXp(baseXpReward: 20, totalQuestions: 8, correctCount: 3, xpAlreadyEarnedForLessonToday: 0);

        result.IsPassed.Should().BeFalse();
        result.XpAwarded.Should().Be(0);
    }

    [Fact]
    public void CalculateLessonXp_ExceedingDailyCap_ShouldClampXpToRemainingCap()
    {
        var result = _sut.CalculateLessonXp(baseXpReward: 20, totalQuestions: 8, correctCount: 8, xpAlreadyEarnedForLessonToday: 30, dailyLessonXpCap: 40);

        result.IsPassed.Should().BeTrue();
        result.XpAwarded.Should().Be(10);
        result.HitDailyLessonCap.Should().BeTrue();
    }

    [Fact]
    public void UpdateStreak_ConsecutiveDay_ShouldIncrementAndUpdateLongest()
    {
        var yesterday = new DateOnly(2026, 12, 20);
        var today = new DateOnly(2026, 12, 21);

        var result = _sut.UpdateStreak(yesterday, today, currentStreak: 4, longestStreak: 4);

        result.CurrentStreak.Should().Be(5);
        result.LongestStreak.Should().Be(5);
        result.StreakIncremented.Should().BeTrue();
    }

    [Fact]
    public void UpdateStreak_SameDay_ShouldKeepCurrentStreak()
    {
        var today = new DateOnly(2026, 12, 21);

        var result = _sut.UpdateStreak(today, today, currentStreak: 3, longestStreak: 7);

        result.CurrentStreak.Should().Be(3);
        result.LongestStreak.Should().Be(7);
        result.StreakIncremented.Should().BeFalse();
    }

    [Fact]
    public void UpdateStreak_MissedDay_ShouldResetCurrentToOneButKeepLongest()
    {
        var twoDaysAgo = new DateOnly(2026, 12, 19);
        var today = new DateOnly(2026, 12, 21);

        var result = _sut.UpdateStreak(twoDaysAgo, today, currentStreak: 6, longestStreak: 10);

        result.CurrentStreak.Should().Be(1);
        result.LongestStreak.Should().Be(10);
        result.StreakIncremented.Should().BeTrue();
    }

    [Fact]
    public void ResolveLocalDate_LateUtcTime_ShouldRollOverToNextDayInUtcPlus7()
    {
        // 2026-12-20 18:30 UTC == 2026-12-21 01:30 UTC+7
        var utc = new DateTime(2026, 12, 20, 18, 30, 0, DateTimeKind.Utc);
        var localDate = _sut.ResolveLocalDate(utc, "Asia/Ho_Chi_Minh");

        localDate.Should().Be(new DateOnly(2026, 12, 21));
    }

    [Theory]
    [InlineData(ExerciseType.MultipleChoice, """{"options":["A","B"],"correctIndex":1}""", true)]
    [InlineData(ExerciseType.MultipleChoice, """{"options":["A"],"correctIndex":0}""", false)]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"I ___ a student.","acceptedAnswers":["am"]}""", true)]
    [InlineData(ExerciseType.FillBlank, """{"sentenceWithBlank":"No blank here","acceptedAnswers":["am"]}""", false)]
    [InlineData(ExerciseType.MatchPairs, """{"pairs":[{"left":"cat","right":"mèo"},{"left":"dog","right":"chó"}]}""", true)]
    public void ExercisePayloadValidator_ShouldValidatePerType(ExerciseType type, string json, bool expectedValid)
    {
        var (isValid, _) = ExercisePayloadValidator.Validate(type, json);
        isValid.Should().Be(expectedValid);
    }
}
