using VinaFlash.Application.DTOs;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using FluentAssertions;

namespace VinaFlash.Tests.Unit;

public class ReviewQueueServiceTests
{
    private readonly ReviewQueueService _service = new();
    private readonly DateTime _now = new(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void BuildDailyQueue_OrdersDueCardsBeforeNewCards_AndRespectsDailyNewLimit()
    {
        var deckId = Guid.NewGuid();
        var dueOlder = new Card
        {
            DeckId = deckId,
            FrontText = "due-older",
            RepetitionCount = 2,
            LastReviewedAt = _now.AddDays(-10),
            NextReviewAt = _now.AddDays(-2)
        };
        var dueNewer = new Card
        {
            DeckId = deckId,
            FrontText = "due-newer",
            RepetitionCount = 1,
            LastReviewedAt = _now.AddDays(-2),
            NextReviewAt = _now.AddHours(-1)
        };
        var notDueYet = new Card
        {
            DeckId = deckId,
            FrontText = "future",
            RepetitionCount = 1,
            LastReviewedAt = _now.AddHours(-2),
            NextReviewAt = _now.AddDays(2)
        };
        var deletedDue = new Card
        {
            DeckId = deckId,
            FrontText = "deleted",
            RepetitionCount = 1,
            LastReviewedAt = _now.AddDays(-5),
            NextReviewAt = _now.AddDays(-1),
            IsDeleted = true
        };
        var new1 = new Card { DeckId = deckId, FrontText = "new-1", CreatedAt = _now.AddMinutes(-30) };
        var new2 = new Card { DeckId = deckId, FrontText = "new-2", CreatedAt = _now.AddMinutes(-20) };
        var new3 = new Card { DeckId = deckId, FrontText = "new-3", CreatedAt = _now.AddMinutes(-10) };

        var queue = _service.BuildDailyQueue(
            new[] { new3, dueNewer, notDueYet, deletedDue, new1, dueOlder, new2 },
            dailyNewCardLimit: 3,
            newCardsReviewedToday: 1, // Còn quota 2 thẻ mới
            utcNow: _now);

        queue.Select(c => c.FrontText)
            .Should()
            .Equal("due-older", "due-newer", "new-1", "new-2");
    }

    [Fact]
    public void BuildDailyQueue_WhenNewQuotaReached_StillReturnsDueCardsOnly()
    {
        var deckId = Guid.NewGuid();
        var dueCard = new Card
        {
            DeckId = deckId,
            FrontText = "due",
            RepetitionCount = 1,
            LastReviewedAt = _now.AddDays(-2),
            NextReviewAt = _now.AddDays(-1)
        };
        var newCard = new Card { DeckId = deckId, FrontText = "new" };

        var queue = _service.BuildDailyQueue(
            new[] { dueCard, newCard },
            dailyNewCardLimit: 10,
            newCardsReviewedToday: 10,
            utcNow: _now);

        queue.Should().ContainSingle().Which.FrontText.Should().Be("due");
    }

    [Fact]
    public void CalculateStats_WithEmptyLogs_ReturnsAllZeros()
    {
        var stats = _service.CalculateStats(Array.Empty<ReviewLog>(), _now);

        stats.ReviewedTodayCount.Should().Be(0);
        stats.CurrentStreakDays.Should().Be(0);
        stats.RetentionRatePercent.Should().Be(0.0);
        stats.TotalReviews.Should().Be(0);
    }

    [Fact]
    public void CalculateStats_ComputesTodayCountStreakAndRetentionAccurately()
    {
        var logs = new[]
        {
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddHours(-2) },       // Hôm nay
            new ReviewLog { Rating = ReviewRating.Again, ReviewedAt = _now.AddHours(-1) },      // Hôm nay
            new ReviewLog { Rating = ReviewRating.Easy, ReviewedAt = _now.AddDays(-1) },        // Hôm qua
            new ReviewLog { Rating = ReviewRating.Hard, ReviewedAt = _now.AddDays(-2) },        // 2 ngày trước
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddDays(-5) },        // Đứt chuỗi
            new ReviewLog { Rating = ReviewRating.Again, ReviewedAt = _now, IsDeleted = true }  // Bỏ qua
        };

        var stats = _service.CalculateStats(logs, _now);

        stats.ReviewedTodayCount.Should().Be(2);
        stats.CurrentStreakDays.Should().Be(3); // Hôm nay + hôm qua + 2 ngày trước
        stats.TotalReviews.Should().Be(5);
        stats.RetentionRatePercent.Should().Be(80.0); // 4/5 lượt không phải Again
    }

    [Fact]
    public void CalculateStats_PreservesStreakWhenYesterdayWasStudiedEvenIfTodayHasNoReviewsYet()
    {
        var logs = new[]
        {
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddDays(-1) },
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddDays(-2) }
        };

        var stats = _service.CalculateStats(logs, _now);

        stats.ReviewedTodayCount.Should().Be(0);
        stats.CurrentStreakDays.Should().Be(2);
    }

    /// <summary>0 giờ 10 ngày 31/12 ở Việt Nam vẫn là 17 giờ 10 ngày 30/12 theo giờ quốc tế.</summary>
    [Fact]
    public void JustAfterMidnightInVietnam_IsAlreadyTheNewDay()
    {
        var now = new DateTime(2026, 12, 30, 17, 10, 0, DateTimeKind.Utc);
        var logs = new[]
        {
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = now.AddMinutes(-5) },
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = now.AddMinutes(-30) }
        };

        _service.BuildDailyActivity(logs, 7, now).TakeLast(2).Should().Equal(new DailyActivityDto(new DateOnly(2026, 12, 30), 1, 1), new DailyActivityDto(new DateOnly(2026, 12, 31), 1, 1));
        var stats = _service.CalculateStats(logs, now);
        stats.ReviewedTodayCount.Should().Be(1);
        stats.CurrentStreakDays.Should().Be(2);
        ReviewQueueService.StartOfDay(now).Should().Be(new DateTime(2026, 12, 30, 17, 0, 0, DateTimeKind.Utc));
    }

    [Fact]
    public void BuildDailyActivity_ReturnsContinuousSevenDaySeriesWithZeroesForMissingDays()
    {
        var logs = new[]
        {
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddHours(-1) },
            new ReviewLog { Rating = ReviewRating.Again, ReviewedAt = _now.AddHours(-2) },
            new ReviewLog { Rating = ReviewRating.Easy, ReviewedAt = _now.AddDays(-3) },
            new ReviewLog { Rating = ReviewRating.Good, ReviewedAt = _now.AddDays(-10) } // Ngoài cửa sổ 7 ngày
        };

        var series = _service.BuildDailyActivity(logs, days: 7, utcNow: _now);

        series.Should().HaveCount(7);
        series.First().Date.Should().Be(DateOnly.FromDateTime(_now.AddDays(-6)));
        series.Last().Date.Should().Be(DateOnly.FromDateTime(_now));
        series.Last().TotalReviews.Should().Be(2);
        series.Last().RememberedCount.Should().Be(1);
        series.Single(d => d.Date == DateOnly.FromDateTime(_now.AddDays(-3))).TotalReviews.Should().Be(1);
        series.Count(d => d.TotalReviews == 0).Should().Be(5);
    }
}
