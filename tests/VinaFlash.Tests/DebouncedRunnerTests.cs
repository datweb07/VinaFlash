using VinaFlash.Application.Common;

namespace VinaFlash.Tests;

/// <summary>Đồng bộ ngầm chạy qua lớp này; trước đây lần hẹn tự hủy chính mình nên không bao giờ chạy.</summary>
public sealed class DebouncedRunnerTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(40);

    private static async Task<bool> WaitUntil(Func<bool> done)
    {
        for (int i = 0; i < 200 && !done(); i++) await Task.Delay(20);
        return done();
    }

    [Fact]
    public async Task Scheduled_Runs_WithATokenThatIsNotCancelled()
    {
        bool? cancelled = null;
        using var runner = new DebouncedRunner(ct => { cancelled = ct.IsCancellationRequested; return Task.CompletedTask; });
        runner.Schedule(Short);
        Assert.True(await WaitUntil(() => cancelled is not null));
        Assert.False(cancelled);
    }

    [Fact]
    public async Task ManyInARow_RunOnce()
    {
        int runs = 0;
        using var runner = new DebouncedRunner(_ => { Interlocked.Increment(ref runs); return Task.CompletedTask; });
        for (int i = 0; i < 5; i++) runner.Schedule(TimeSpan.FromMilliseconds(150));
        Assert.True(await WaitUntil(() => runs > 0));
        await Task.Delay(300);
        Assert.Equal(1, runs);
    }

    [Fact]
    public async Task ScheduledDuringARun_RunsAfterIt_AndNeverOverlaps()
    {
        int runs = 0, active = 0, most = 0;
        var first = new TaskCompletionSource();
        using var runner = new DebouncedRunner(async _ =>
        {
            most = Math.Max(most, Interlocked.Increment(ref active));
            if (Interlocked.Increment(ref runs) == 1) await first.Task;
            Interlocked.Decrement(ref active);
        });
        var now = runner.RunNowAsync();
        runner.Schedule(Short);
        await runner.RunNowAsync(); // đang bận: bỏ qua nhưng không xóa lần đã hẹn
        await Task.Delay(150);
        Assert.Equal(1, runs);
        first.SetResult();
        await now;
        Assert.True(await WaitUntil(() => runs == 2));
        Assert.Equal(1, most);
    }
}
