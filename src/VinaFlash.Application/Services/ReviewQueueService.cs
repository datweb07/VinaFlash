using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Services;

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

    /// <summary>Ngày học tính theo giờ Việt Nam như chuỗi ngày và nhiệm vụ. Tính theo giờ quốc tế thì từ nửa đêm tới 7 giờ sáng vẫn là "hôm qua".</summary>
    private static DateOnly Day(DateTime utc) => DateOnly.FromDateTime(utc.AddHours(7));

    /// <summary>Lúc ngày học đang diễn ra bắt đầu, theo giờ quốc tế.</summary>
    public static DateTime StartOfDay(DateTime utcNow) => DateTime.SpecifyKind(utcNow.AddHours(7).Date.AddHours(-7), DateTimeKind.Utc);

    public StudyStatsDto CalculateStats(IEnumerable<ReviewLog> logs, DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(logs);

        var activeLogs = logs.Where(l => !l.IsDeleted).ToList();
        if (activeLogs.Count == 0)
        {
            return new StudyStatsDto(0, 0, 0.0, 0);
        }

        var todayDate = Day(utcNow);
        int reviewedToday = activeLogs.Count(l => Day(l.ReviewedAt) == todayDate);

        // Tỷ lệ nhớ = số lượt không bấm Again (Hard/Good/Easy) / tổng số lượt ôn
        int rememberedCount = activeLogs.Count(l => l.Rating != ReviewRating.Again);
        double retentionRate = Math.Round(rememberedCount * 100.0 / activeLogs.Count, 1, MidpointRounding.AwayFromZero);

        // Tính streak: nếu hôm nay đã học thì đếm lùi từ hôm nay;
        // nếu hôm nay chưa học nhưng hôm qua có học thì giữ streak tính đến hôm qua.
        var reviewDates = activeLogs
            .Select(l => Day(l.ReviewedAt))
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

    public IReadOnlyList<DailyActivityDto> BuildDailyActivity(
        IEnumerable<ReviewLog> logs,
        int days,
        DateTime utcNow)
    {
        ArgumentNullException.ThrowIfNull(logs);
        if (days <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(days), "Days must be greater than 0.");
        }

        var today = Day(utcNow);
        var startDate = today.AddDays(-(days - 1));

        var grouped = logs
            .Where(l => !l.IsDeleted)
            .GroupBy(l => Day(l.ReviewedAt))
            .ToDictionary(
                g => g.Key,
                g => (Total: g.Count(), Remembered: g.Count(x => x.Rating != ReviewRating.Again)));

        var result = new List<DailyActivityDto>(days);
        for (int i = 0; i < days; i++)
        {
            var date = startDate.AddDays(i);
            if (grouped.TryGetValue(date, out var counts))
            {
                result.Add(new DailyActivityDto(date, counts.Total, counts.Remembered));
            }
            else
            {
                result.Add(new DailyActivityDto(date, 0, 0));
            }
        }

        return result;
    }
}
