namespace VinaFlash.Application.Services;

public sealed record XpCalculationResult(
    int XpAwarded,
    bool IsPassed,
    double AccuracyPercent,
    bool HitDailyLessonCap);

public sealed record StreakUpdateResult(
    int CurrentStreak,
    int LongestStreak,
    DateOnly LastStudyDateLocal,
    bool StreakIncremented);

public sealed record StreakUpdateWithFreezeResult(
    int CurrentStreak,
    int LongestStreak,
    DateOnly LastStudyDateLocal,
    bool StreakIncremented,
    bool StreakFreezeConsumed);

public interface IXpStreakCalculator
{
    DateOnly ResolveLocalDate(DateTime utcNow, string? timeZoneId);
    XpCalculationResult CalculateLessonXp(
        int baseXpReward,
        int totalQuestions,
        int correctCount,
        int xpAlreadyEarnedForLessonToday,
        int dailyLessonXpCap = 40);
    StreakUpdateResult UpdateStreak(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int longestStreak);
    StreakUpdateWithFreezeResult UpdateStreakWithFreeze(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int longestStreak,
        int availableStreakFreezes);

    /// <summary>
    /// Chuỗi thực sự còn hiệu lực tại <paramref name="todayLocal"/>. Giá trị lưu trong database chỉ đổi khi người dùng học,
    /// nên mọi nơi HIỂN THỊ chuỗi phải đi qua hàm này.
    /// </summary>
    int GetEffectiveStreak(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int availableStreakFreezes);
}

/// <summary>
/// Logic tính XP chống gian lận (có trần XP/bài/ngày) và tính Streak theo múi giờ người dùng (mặc định UTC+7).
/// Dùng chung giữa Mobile (hiển thị tạm thời) và Backend (nguồn sự thật).
/// </summary>
public sealed class XpStreakCalculator : IXpStreakCalculator
{
    public const double PassAccuracyThreshold = 0.5;
    public const int DefaultDailyLessonXpCap = 40;

    public DateOnly ResolveLocalDate(DateTime utcNow, string? timeZoneId)
    {
        // Database có thể trả giờ UTC mà không ghi Kind; coi là giờ máy thì lệch sang ngày hôm trước
        var utc = utcNow.Kind == DateTimeKind.Local ? utcNow.ToUniversalTime() : DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

        if (!string.IsNullOrWhiteSpace(timeZoneId))
        {
            try
            {
                var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
                var local = TimeZoneInfo.ConvertTimeFromUtc(utc, tz);
                return DateOnly.FromDateTime(local);
            }
            catch (TimeZoneNotFoundException)
            {
                // Fallback bên dưới cho tên múi giờ IANA/Windows khác nhau
            }
            catch (InvalidTimeZoneException)
            {
            }
        }

        // Mặc định UTC+7 (Việt Nam) nếu không tìm thấy múi giờ hệ điều hành
        var vnTime = utc.AddHours(7);
        return DateOnly.FromDateTime(vnTime);
    }

    public XpCalculationResult CalculateLessonXp(
        int baseXpReward,
        int totalQuestions,
        int correctCount,
        int xpAlreadyEarnedForLessonToday,
        int dailyLessonXpCap = DefaultDailyLessonXpCap)
    {
        if (totalQuestions <= 0 || correctCount < 0)
        {
            return new XpCalculationResult(0, false, 0, false);
        }

        int safeCorrect = Math.Clamp(correctCount, 0, totalQuestions);
        double ratio = (double)safeCorrect / totalQuestions;
        double accuracyPercent = Math.Round(ratio * 100.0, 1);
        bool isPassed = ratio >= PassAccuracyThreshold;

        if (!isPassed)
        {
            return new XpCalculationResult(0, false, accuracyPercent, false);
        }

        int safeBase = Math.Max(5, baseXpReward);
        // Điểm tỉ lệ theo độ chính xác + thưởng 20% nếu đạt 100%
        int rawXp = (int)Math.Round(safeBase * ratio, MidpointRounding.AwayFromZero);
        if (safeCorrect == totalQuestions)
        {
            rawXp += (int)Math.Round(safeBase * 0.2, MidpointRounding.AwayFromZero);
        }

        rawXp = Math.Max(1, rawXp);

        int remainingCap = Math.Max(0, dailyLessonXpCap - Math.Max(0, xpAlreadyEarnedForLessonToday));
        int awarded = Math.Min(rawXp, remainingCap);
        bool hitCap = awarded < rawXp;

        return new XpCalculationResult(awarded, true, accuracyPercent, hitCap);
    }

    public StreakUpdateResult UpdateStreak(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int longestStreak)
    {
        int safeCurrent = Math.Max(0, currentStreak);
        int safeLongest = Math.Max(safeCurrent, longestStreak);

        // Lớn hơn hôm nay khi người dùng đổi sang múi giờ phía tây: vẫn là đã học, không được tính là đứt chuỗi.
        if (lastStudyDateLocal.HasValue && lastStudyDateLocal.Value >= todayLocal)
        {
            // Đã học hôm nay: giữ nguyên streak (hoặc đảm bảo tối thiểu 1)
            int kept = Math.Max(1, safeCurrent);
            return new StreakUpdateResult(kept, Math.Max(safeLongest, kept), lastStudyDateLocal.Value, false);
        }

        if (lastStudyDateLocal.HasValue && lastStudyDateLocal.Value == todayLocal.AddDays(-1))
        {
            int next = safeCurrent + 1;
            return new StreakUpdateResult(next, Math.Max(safeLongest, next), todayLocal, true);
        }

        // Bỏ lỡ ≥ 1 ngày hoặc lần đầu học
        return new StreakUpdateResult(1, Math.Max(safeLongest, 1), todayLocal, true);
    }

    /// <summary>
    /// Cập nhật chuỗi ngày học có hỗ trợ Khiên bảo vệ chuỗi (Streak Freeze):
    /// Tự động tiêu thụ 1 khiên nếu người học bỏ lỡ đúng 1 ngày (lastStudyDateLocal == todayLocal - 2)
    /// và trước đó đang có chuỗi >= 1. Nếu bỏ lỡ >= 2 ngày thì không tiêu khiên lãng phí mà reset về 1.
    /// </summary>
    public StreakUpdateWithFreezeResult UpdateStreakWithFreeze(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int longestStreak,
        int availableStreakFreezes)
    {
        int safeCurrent = Math.Max(0, currentStreak);
        int safeLongest = Math.Max(safeCurrent, longestStreak);

        if (lastStudyDateLocal.HasValue && lastStudyDateLocal.Value >= todayLocal)
        {
            int kept = Math.Max(1, safeCurrent);
            return new StreakUpdateWithFreezeResult(kept, Math.Max(safeLongest, kept), lastStudyDateLocal.Value, false, false);
        }

        if (lastStudyDateLocal.HasValue && lastStudyDateLocal.Value == todayLocal.AddDays(-1))
        {
            int next = safeCurrent + 1;
            return new StreakUpdateWithFreezeResult(next, Math.Max(safeLongest, next), todayLocal, true, false);
        }

        // Bỏ lỡ đúng 1 ngày (cách 2 ngày) -> tự dùng 1 Streak Freeze để bảo toàn chuỗi
        if (lastStudyDateLocal.HasValue &&
            lastStudyDateLocal.Value == todayLocal.AddDays(-2) &&
            safeCurrent > 0 &&
            availableStreakFreezes > 0)
        {
            int next = safeCurrent + 1;
            return new StreakUpdateWithFreezeResult(next, Math.Max(safeLongest, next), todayLocal, true, true);
        }

        return new StreakUpdateWithFreezeResult(1, Math.Max(safeLongest, 1), todayLocal, true, false);
    }

    public int GetEffectiveStreak(
        DateOnly? lastStudyDateLocal,
        DateOnly todayLocal,
        int currentStreak,
        int availableStreakFreezes)
    {
        if (!lastStudyDateLocal.HasValue || currentStreak <= 0) return 0;

        // Học hôm nay hoặc hôm qua: chuỗi còn nguyên (hôm nay vẫn còn thời gian để học).
        if (lastStudyDateLocal.Value >= todayLocal.AddDays(-1)) return currentStreak;

        // Bỏ lỡ đúng một ngày và còn khiên: học hôm nay thì khiên sẽ giữ chuỗi, khớp với UpdateStreakWithFreeze.
        bool protectedByFreeze = lastStudyDateLocal.Value == todayLocal.AddDays(-2) && availableStreakFreezes > 0;
        return protectedByFreeze ? currentStreak : 0;
    }
}
