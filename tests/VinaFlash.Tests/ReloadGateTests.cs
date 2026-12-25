using VinaFlash.Application.Common;

namespace VinaFlash.Tests;

/// <summary>Xóa bộ thẻ xong danh sách vẫn hiện bộ cũ, vì lần tải lại bị bỏ qua khi trang đang tải.</summary>
public sealed class ReloadGateTests
{
    [Fact]
    public async Task ReloadAskedWhileLoading_ShowsTheNewestData()
    {
        var gate = new ReloadGate();
        var reading = new TaskCompletionSource();
        string data = "cũ", shown = "";
        int loads = 0;

        async Task Load()
        {
            string read = data;
            if (++loads == 1) await reading.Task;
            shown = read;
        }

        var first = gate.RunAsync(Load);
        data = "mới";
        await gate.RunAsync(Load);
        await gate.RunAsync(Load);
        reading.SetResult();
        await first;

        Assert.Equal("mới", shown);
        Assert.Equal(2, loads);
    }

    [Fact]
    public async Task AFailedLoad_DoesNotLockTheGate()
    {
        var gate = new ReloadGate();
        await Assert.ThrowsAsync<InvalidOperationException>(() => gate.RunAsync(() => throw new InvalidOperationException()));
        bool ran = false;
        await gate.RunAsync(() => { ran = true; return Task.CompletedTask; });
        Assert.True(ran);
    }
}
