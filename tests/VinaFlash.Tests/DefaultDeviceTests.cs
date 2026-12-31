using FluentAssertions;
using VinaFlash.Application.Effects;

namespace VinaFlash.Tests;

/// <summary>Đổi tai nghe giữa lúc đang phát: khi nào phải mở lại loa, khi nào phải thử lại.</summary>
public sealed class DefaultDeviceTests
{
    [Fact]
    public void OnlyARealChange_AsksToReopen()
    {
        var watch = new DefaultDeviceWatch("loa máy");
        int opened = watch.Turn;
        watch.Changed("loa máy").Should().BeFalse("vẫn là loa đang dùng");
        watch.Turn.Should().Be(opened);

        watch.Changed("tai nghe").Should().BeTrue();
        watch.Changed("tai nghe").Should().BeFalse("Windows báo lặp lại cho từng vai trò");
        watch.Turn.Should().Be(opened + 1);
    }

    [Fact]
    public void AQuickSwitchThereAndBack_StillReopens()
    {
        var watch = new DefaultDeviceWatch("a");
        int opened = watch.Turn;
        watch.Changed("b");
        watch.Changed("a");
        watch.Turn.Should().NotBe(opened, "có thể đã kịp mở b");
    }

    [Fact]
    public void LosingTheLastDevice_Waits_ThenTheSameOneComingBackCounts()
    {
        var watch = new DefaultDeviceWatch("a");
        int opened = watch.Turn;
        watch.Changed(null).Should().BeFalse("không còn gì để mở");
        watch.Turn.Should().Be(opened);
        watch.Changed("a").Should().BeTrue();
    }

    [Fact]
    public void TheFirstDeviceOnAMachineWithNone_IsAChange() => new DefaultDeviceWatch().Changed("tai nghe").Should().BeTrue();

    [Fact]
    public void Retry_GivesUpAtOnceWithoutASpeaker_ButWaitsBrieflyAfterOneIsPulled()
    {
        var retry = new DeviceRetry();
        retry.Failed().Should().BeNull("máy vốn không có loa");

        retry.Worked();
        var waits = new List<int>();
        while (retry.Failed() is { } wait) waits.Add(wait);
        waits.Should().BeInAscendingOrder().And.HaveCountGreaterThan(2);
        waits.Sum().Should().BeLessThan(2500, "chờ lâu hơn thì tiếng tới muộn, nghe còn khó chịu hơn im");

        retry.Worked();
        retry.Failed().Should().Be(waits[0], "chạy lại được thì tính từ đầu");
    }
}
