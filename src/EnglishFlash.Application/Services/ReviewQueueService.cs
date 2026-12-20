using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Application.Services;

/// <summary>
/// Xây dựng hàng đợi ôn tập hằng ngày và tính toán thống kê học tập (thuần logic, không phụ thuộc DB).
/// </summary>
public sealed class ReviewQueueService : IReviewQueueService
{
    public IReadOnlyList<Card> BuildDailyQueue(
        IEnumerable<Card> deckCards,
        int dailyNewCardLimit,
        int newCardsReviewedToday,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(deckCards);

        var activeCards = deckCards.Where(c => !c.IsDeleted).ToList();

        // 1. Ưu tiên thẻ đến hạn (quá hạn lâu nhất xếp trước)
        var dueCards = activeCards
            .Where(c => c.IsDue(utcNow))
            .OrderBy(c => c.NextReviewAt)
            .ThenBy(c => c.CreatedAt);

        // 2. Sau đó lấy thẻ mới trong hạn mức còn lại của ngày hôm nay
        int remainingNewQuota = Math.Max(0, dailyNewCardLimit - Math.Max(0, newCardsReviewedToday));
        var newCards = activeCards
            .Where(c => c.IsNew)
            .OrderBy(c => c.CreatedAt)
            .Take(remainingNewQuota);

        return dueCards.Concat(newCards).ToList();
    }

    public StudyStatsDto CalculateStats(IEnumerable<ReviewLog> logs, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(logs);

        var activeLogs = logs.Where(l => !l.IsDeleted).ToList();
        if (activeLogs.Count == 0)
        {
            return new StudyStatsDto(0, 0, 0.0, 0);
        }

        var todayDate = DateOnly.FromDateTime(utcNow);
        int reviewedToday = activeLogs.Count(l => DateOnly.FromDateTime(l.ReviewedAt) == todayDate);

        // Tỷ lệ nhớ = số lượt không bấm Again (Hard/Good/Easy) / tổng số lượt ôn
        int rememberedCount = activeLogs.Count(l => l.Rating != ReviewRating.Again);
        double retentionRate = Math.Round(rememberedCount * 100.0 / activeLogs.Count, 1, MidpointRounding.AwayFromZero);

        // Tính streak: nếu hôm nay đã học thì đếm lùi từ hôm nay;
        // nếu hôm nay chưa học nhưng hôm qua có học thì giữ streak tính đến hôm qua.
        var reviewDates = activeLogs
            .Select(l => DateOnly.FromDateTime(l.ReviewedAt))
            .Distinct()
            .ToHashSet();

        int streak = 0;
        var cursor = reviewDates.Contains(todayDate) ? todayDate : todayDate.AddDays(-1);
        while (reviewDates.Contains(cursor))
        {
            streak++;
            cursor = cursor.AddDays(-1);
        }

        return new StudyStatsDto(
            ReviewedTodayCount: reviewedToday,
            CurrentStreakDays: streak,
            RetentionRatePercent: retentionRate,
            TotalReviews: activeLogs.Count);
    }
}
