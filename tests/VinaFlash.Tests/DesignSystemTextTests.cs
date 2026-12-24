using VinaFlash.Application.Services;
using Xunit;

namespace VinaFlash.Tests;

public class DesignSystemTextTests
{
    [Theory]
    [InlineData(-1, "Đã kết thúc")]
    [InlineData(0, "Đã kết thúc")]
    [InlineData(1, "Còn 1 phút")]
    [InlineData(59 * 60, "Còn 59 phút")]
    [InlineData(60 * 60, "Còn 1 giờ")]
    [InlineData(23 * 3600 + 3599, "Còn 23 giờ")]
    [InlineData(3 * 86400 + 7200, "Còn 3 ngày")]
    public void Countdown_UsesLargestUnit(int seconds, string expected) =>
        Assert.Equal(expected, CountdownText.Format(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Calendar_StartsOnMondayAndFillsWholeWeeks()
    {
        // 01/02/2027 là thứ Hai, 28 ngày: đúng 4 tuần, không có ô đệm
        var cells = Build(new DateOnly(2027, 2, 15), today: new DateOnly(2027, 2, 15));
        Assert.Equal(28, cells.Count);
        Assert.Equal(new DateOnly(2027, 2, 1), cells[0].Date);

        // 01/11/2026 là Chủ nhật: 6 ô đệm, 30 ngày, đủ 6 tuần
        var padded = Build(new DateOnly(2026, 11, 1), today: new DateOnly(2026, 11, 1));
        Assert.Equal(42, padded.Count);
        Assert.Null(padded[5].Date);
        Assert.Equal(new DateOnly(2026, 11, 1), padded[6].Date);
    }

    [Fact]
    public void Calendar_MarksStudiedFrozenTodayAndFuture()
    {
        var today = new DateOnly(2027, 2, 10);
        var cells = Build(today, today,
            studied: [new(2027, 2, 8), new(2027, 2, 9)],
            frozen: [new(2027, 2, 7), new(2027, 2, 9)]);

        CalendarCell Day(int day) => cells.Single(c => c.Date == new DateOnly(2027, 2, day));
        Assert.Equal(CalendarDayKind.Frozen, Day(7).Kind);
        Assert.Equal(CalendarDayKind.Studied, Day(8).Kind);
        Assert.Equal(CalendarDayKind.Studied, Day(9).Kind); // học thật được ưu tiên hơn khiên
        Assert.True(Day(10).IsToday);
        Assert.False(Day(10).IsFuture);
        Assert.True(Day(11).IsFuture);
    }

    private static IReadOnlyList<CalendarCell> Build(
        DateOnly month, DateOnly today, DateOnly[]? studied = null, DateOnly[]? frozen = null) =>
        StreakCalendarGrid.Build(month, (studied ?? []).ToHashSet(), (frozen ?? []).ToHashSet(), today);
}
