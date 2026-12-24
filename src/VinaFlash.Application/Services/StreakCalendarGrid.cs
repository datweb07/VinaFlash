namespace VinaFlash.Application.Services;

public enum CalendarDayKind { None, Studied, Frozen }

/// <summary>Một ô trên lịch chuỗi ngày. <see cref="Date"/> null là ô đệm đầu hoặc cuối tháng.</summary>
public sealed record CalendarCell(DateOnly? Date, CalendarDayKind Kind, bool IsToday, bool IsFuture);

public static class StreakCalendarGrid
{
    /// <summary>Dựng lưới 7 cột bắt đầu từ thứ Hai. Ngày vừa học vừa dùng khiên được tính là đã học.</summary>
    public static IReadOnlyList<CalendarCell> Build(
        DateOnly month,
        IReadOnlySet<DateOnly> studied,
        IReadOnlySet<DateOnly> frozen,
        DateOnly today)
    {
        var first = new DateOnly(month.Year, month.Month, 1);
        var padding = new CalendarCell(null, CalendarDayKind.None, false, false);

        int leading = ((int)first.DayOfWeek + 6) % 7;
        var cells = new List<CalendarCell>(42);
        cells.AddRange(Enumerable.Repeat(padding, leading));

        for (int day = 1; day <= DateTime.DaysInMonth(month.Year, month.Month); day++)
        {
            var date = new DateOnly(month.Year, month.Month, day);
            var kind = studied.Contains(date) ? CalendarDayKind.Studied
                : frozen.Contains(date) ? CalendarDayKind.Frozen
                : CalendarDayKind.None;
            cells.Add(new CalendarCell(date, kind, date == today, date > today));
        }

        while (cells.Count % 7 != 0) cells.Add(padding);
        return cells;
    }
}
