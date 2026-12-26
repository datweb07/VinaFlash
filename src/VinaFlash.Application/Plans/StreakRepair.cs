using VinaFlash.Domain.Entities;

namespace VinaFlash.Application.Plans;

/// <summary>Sửa chuỗi ngày: nối lại chuỗi vừa đứt vì nghỉ vài hôm. Thuần tính toán.</summary>
public static class StreakRepair
{
    public const int MaxMissedDays = 3;

    /// <summary>Sau khi học lại, còn bao nhiêu ngày để kịp sửa.</summary>
    public const int GraceDays = 3;

    /// <param name="Streak">Chuỗi sau khi sửa.</param>
    /// <param name="LastDay">Ngày học cuối cùng ghi trong hồ sơ sau khi sửa.</param>
    /// <param name="Missed">Những ngày được tính như có khiên.</param>
    public sealed record Plan(int Streak, DateOnly LastDay, IReadOnlyList<DateOnly> Missed);

    /// <param name="effective">Chuỗi còn hiệu lực hôm nay, đã tính khiên.</param>
    public static Plan? For(UserProfileStats stats, DateOnly today, int effective)
    {
        // Chưa học lại: chuỗi còn trong hồ sơ nhưng đã hết hiệu lực
        if (effective == 0 && stats.CurrentStreak > 1 && stats.LastStudyDateLocal is { } last && last < today)
        {
            var missed = Between(last, today);
            return missed.Count is > 0 and <= MaxMissedDays ? new Plan(stats.CurrentStreak, today.AddDays(-1), missed) : null;
        }

        // Đã học lại và chuỗi bắt đầu từ 1
        if (stats.LostStreak > 1 && stats.LostStreakLastDay is { } lostDay && stats.LostStreakOn is { } on
            && effective > 0 && stats.LastStudyDateLocal is { } current && today.DayNumber - on.DayNumber <= GraceDays)
        {
            var missed = Between(lostDay, on);
            return missed.Count is > 0 and <= MaxMissedDays ? new Plan(stats.LostStreak + stats.CurrentStreak, current, missed) : null;
        }

        return null;
    }

    private static List<DateOnly> Between(DateOnly last, DateOnly next)
    {
        var days = new List<DateOnly>();
        for (var day = last.AddDays(1); day < next && days.Count <= MaxMissedDays; day = day.AddDays(1)) days.Add(day);
        return days;
    }
}
