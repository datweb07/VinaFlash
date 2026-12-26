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

/// <summary>Hình dáng dải màu nối các ngày liền nhau của một ô lịch.</summary>
/// <param name="JoinsLeft">Ngày ngay trước, cùng hàng, cũng giữ được chuỗi.</param>
/// <param name="JoinsRight">Ngày ngay sau, cùng hàng, cũng giữ được chuỗi.</param>
/// <param name="IsPerfectWeek">Cả bảy ngày trong hàng đều đã học, không ngày nào phải dùng khiên.</param>
public readonly record struct StreakBand(bool JoinsLeft, bool JoinsRight, bool IsPerfectWeek);

public static class StreakBands
{
    public static IReadOnlyList<StreakBand> Of(IReadOnlyList<CalendarCell> cells)
    {
        var bands = new StreakBand[cells.Count];
        for (int i = 0; i < cells.Count; i++)
        {
            if (!Kept(i)) continue;
            int row = i / 7 * 7;
            bands[i] = new StreakBand(
                i > row && Kept(i - 1),
                i < row + 6 && i + 1 < cells.Count && Kept(i + 1),
                row + 7 <= cells.Count && Enumerable.Range(row, 7).All(j => cells[j].Kind == CalendarDayKind.Studied));
        }

        return bands;

        bool Kept(int i) => cells[i].Kind != CalendarDayKind.None;
    }
}
