using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Application.DTOs;

public record Sm2CalculationResult(
    int RepetitionCount,
    int IntervalDays,
    double EaseFactor,
    DateTime NextReviewAt);

public record SubmitReviewRequest(
    Guid CardId,
    ReviewRating Rating);

public record ReviewResultDto(
    Guid CardId,
    ReviewRating Rating,
    int RepetitionCount,
    int IntervalDays,
    double EaseFactor,
    DateTime NextReviewAt);

public record StudyStatsDto(
    int ReviewedTodayCount,
    int CurrentStreakDays,
    double RetentionRatePercent,
    int TotalReviews);

public record DailyActivityDto(
    DateOnly Date,
    int TotalReviews,
    int RememberedCount);
