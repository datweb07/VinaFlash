using EnglishFlash.Application.Services;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Domain.Enums;
using FluentAssertions;

namespace EnglishFlash.Tests.Unit;

public class Sm2SchedulerTests
{
    private readonly Sm2Scheduler _scheduler = new();
    private readonly DateTime _now = new(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Calculate_GoodRating_FollowsStandardSm2Progression()
    {
        // Lần 1: 1 ngày
        var first = _scheduler.Calculate(0, 0, Card.DefaultEaseFactor, ReviewRating.Good, _now);
        first.RepetitionCount.Should().Be(1);
        first.IntervalDays.Should().Be(1);
        first.EaseFactor.Should().Be(2.5);
        first.NextReviewAt.Should().Be(_now.AddDays(1));

        // Lần 2: 6 ngày
        var second = _scheduler.Calculate(first.RepetitionCount, first.IntervalDays, first.EaseFactor, ReviewRating.Good, _now.AddDays(1));
        second.RepetitionCount.Should().Be(2);
        second.IntervalDays.Should().Be(6);
        second.EaseFactor.Should().Be(2.5);

        // Lần 3: round(6 * 2.5) = 15 ngày
        var third = _scheduler.Calculate(second.RepetitionCount, second.IntervalDays, second.EaseFactor, ReviewRating.Good, _now.AddDays(7));
        third.RepetitionCount.Should().Be(3);
        third.IntervalDays.Should().Be(15);
        third.EaseFactor.Should().Be(2.5);
    }

    [Fact]
    public void Calculate_AgainRating_ResetsRepetitionAndIntervalToOneDay()
    {
        var result = _scheduler.Calculate(
            currentRepetition: 5,
            currentIntervalDays: 30,
            currentEaseFactor: 2.5,
            rating: ReviewRating.Again,
            utcNow: _now);

        result.RepetitionCount.Should().Be(0);
        result.IntervalDays.Should().Be(1);
        result.EaseFactor.Should().BeLessThan(2.5);
        result.EaseFactor.Should().BeGreaterThanOrEqualTo(Card.MinEaseFactor);
        result.NextReviewAt.Should().Be(_now.AddDays(1));
    }

    [Fact]
    public void Calculate_RepeatedAgainRatings_NeverDropsEaseFactorBelowMinimum()
    {
        double ease = Card.DefaultEaseFactor;
        int rep = 3;
        int interval = 10;

        for (int i = 0; i < 15; i++)
        {
            var result = _scheduler.Calculate(rep, interval, ease, ReviewRating.Again, _now.AddDays(i));
            result.EaseFactor.Should().BeGreaterThanOrEqualTo(Card.MinEaseFactor);
            ease = result.EaseFactor;
            rep = result.RepetitionCount;
            interval = result.IntervalDays;
        }

        ease.Should().Be(Card.MinEaseFactor);
    }

    [Fact]
    public void Calculate_HardRating_GrowsSlowerThanGoodAndDecreasesEaseFactor()
    {
        var first = _scheduler.Calculate(0, 0, 2.5, ReviewRating.Hard, _now);
        first.RepetitionCount.Should().Be(1);
        first.IntervalDays.Should().Be(1);
        first.EaseFactor.Should().Be(2.36);

        var second = _scheduler.Calculate(1, 1, 2.36, ReviewRating.Hard, _now);
        second.RepetitionCount.Should().Be(2);
        second.IntervalDays.Should().Be(3);
        second.EaseFactor.Should().Be(2.22);

        var third = _scheduler.Calculate(2, 10, 2.22, ReviewRating.Hard, _now);
        third.RepetitionCount.Should().Be(3);
        third.IntervalDays.Should().Be(12); // round(10 * 1.2)
    }

    [Fact]
    public void Calculate_EasyRating_IncreasesEaseFactorAndAppliesBonusInterval()
    {
        var first = _scheduler.Calculate(0, 0, 2.5, ReviewRating.Easy, _now);
        first.RepetitionCount.Should().Be(1);
        first.IntervalDays.Should().Be(4);
        first.EaseFactor.Should().Be(2.6);

        var third = _scheduler.Calculate(2, 10, 2.5, ReviewRating.Easy, _now);
        third.RepetitionCount.Should().Be(3);
        third.EaseFactor.Should().Be(2.6);
        third.IntervalDays.Should().Be(34); // round(10 * 2.6 * 1.3) = round(33.8) = 34
    }

    [Fact]
    public void Calculate_CorruptedNegativeOrLowInputs_AreNormalizedSafely()
    {
        var result = _scheduler.Calculate(
            currentRepetition: -3,
            currentIntervalDays: -10,
            currentEaseFactor: 0.2,
            rating: ReviewRating.Good,
            utcNow: _now);

        result.RepetitionCount.Should().Be(1);
        result.IntervalDays.Should().Be(1);
        result.EaseFactor.Should().Be(Card.MinEaseFactor);
    }

    [Fact]
    public void Calculate_InvalidRatingEnum_ThrowsArgumentOutOfRangeException()
    {
        Action act = () => _scheduler.Calculate(0, 0, 2.5, (ReviewRating)99, _now);
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void ApplyReview_UpdatesCardStateAndReturnsMatchingReviewLog()
    {
        var userId = Guid.NewGuid();
        var card = new Card
        {
            DeckId = Guid.NewGuid(),
            FrontText = "resilient",
            BackText = "kiên cường, có khả năng phục hồi",
            RepetitionCount = 1,
            IntervalDays = 1,
            EaseFactor = 2.5
        };

        var log = _scheduler.ApplyReview(card, ReviewRating.Good, _now, userId);

        card.RepetitionCount.Should().Be(2);
        card.IntervalDays.Should().Be(6);
        card.EaseFactor.Should().Be(2.5);
        card.LastReviewedAt.Should().Be(_now);
        card.NextReviewAt.Should().Be(_now.AddDays(6));
        card.UpdatedAt.Should().Be(_now);

        log.CardId.Should().Be(card.Id);
        log.UserId.Should().Be(userId);
        log.Rating.Should().Be(ReviewRating.Good);
        log.PreviousIntervalDays.Should().Be(1);
        log.NewIntervalDays.Should().Be(6);
        log.NewEaseFactor.Should().Be(2.5);
        log.ReviewedAt.Should().Be(_now);
    }
}
