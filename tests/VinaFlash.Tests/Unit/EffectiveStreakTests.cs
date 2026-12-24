using FluentAssertions;
using VinaFlash.Application.Services;

namespace VinaFlash.Tests.Unit;

public sealed class EffectiveStreakTests
{
    private readonly XpStreakCalculator _sut = new();
    private static readonly DateOnly Today = new(2026, 12, 24);

    [Theory]
    [InlineData(0, 0, 9)]  // đã học hôm nay
    [InlineData(1, 0, 9)]  // học hôm qua, hôm nay chưa: 0 ngày bỏ lỡ
    [InlineData(2, 0, 0)]  // bỏ lỡ 1 ngày, không có khiên
    [InlineData(2, 1, 9)]  // bỏ lỡ 1 ngày, có khiên
    [InlineData(3, 0, 0)]  // bỏ lỡ 2 ngày
    [InlineData(3, 5, 0)]  // bỏ lỡ 2 ngày, khiên không cứu được
    public void EffectiveStreak_ByDaysSinceLastStudy(int daysAgo, int freezes, int expected) =>
        _sut.GetEffectiveStreak(Today.AddDays(-daysAgo), Today, 9, freezes).Should().Be(expected);

    [Fact]
    public void NeverStudied_IsZero() => _sut.GetEffectiveStreak(null, Today, 0, 3).Should().Be(0);

    /// <summary>Số hiển thị phải khớp với điều sẽ xảy ra khi người dùng học ngay lúc này.</summary>
    [Theory]
    [InlineData(1, 0)]
    [InlineData(2, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    public void EffectiveStreak_AgreesWithNextUpdate(int daysAgo, int freezes)
    {
        var last = Today.AddDays(-daysAgo);
        int shown = _sut.GetEffectiveStreak(last, Today, 9, freezes);
        _sut.UpdateStreakWithFreeze(last, Today, 9, 9, freezes).CurrentStreak.Should().Be(shown + 1);
    }

    [Fact]
    public void MidnightIsTheUsersMidnight_NotUtc()
    {
        // 17:30 UTC ngày 25 = 00:30 ngày 26 ở Việt Nam, nhưng vẫn là ngày 25 ở London
        var now = new DateTime(2026, 12, 25, 17, 30, 0, DateTimeKind.Utc);
        var last = new DateOnly(2026, 12, 24);

        _sut.GetEffectiveStreak(last, _sut.ResolveLocalDate(now, "Asia/Ho_Chi_Minh"), 5, 0).Should().Be(0);
        _sut.GetEffectiveStreak(last, _sut.ResolveLocalDate(now, "Europe/London"), 5, 0).Should().Be(5);
    }

    [Fact]
    public void MovingToAWesternTimeZone_DoesNotBreakTheStreak()
    {
        // Học ngày 25 ở Việt Nam, bay sang Los Angeles nơi vẫn đang là ngày 24
        var now = new DateTime(2026, 12, 25, 1, 0, 0, DateTimeKind.Utc);
        var lastInVietnam = _sut.ResolveLocalDate(now, "Asia/Ho_Chi_Minh");
        var todayInLa = _sut.ResolveLocalDate(now, "America/Los_Angeles");
        todayInLa.Should().Be(lastInVietnam.AddDays(-1));

        _sut.GetEffectiveStreak(lastInVietnam, todayInLa, 5, 0).Should().Be(5);

        // Học thêm một bài ở đó: giữ nguyên chuỗi và không lùi ngày học cuối (lùi sẽ cho phép cộng hai lần)
        var update = _sut.UpdateStreakWithFreeze(lastInVietnam, todayInLa, 5, 8, 0);
        update.CurrentStreak.Should().Be(5);
        update.LastStudyDateLocal.Should().Be(lastInVietnam);
        _sut.UpdateStreak(lastInVietnam, todayInLa, 5, 8).CurrentStreak.Should().Be(5);
    }
}
