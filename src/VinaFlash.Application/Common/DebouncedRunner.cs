namespace VinaFlash.Application.Common;

/// <summary>
/// Gộp nhiều lần hẹn liên tiếp thành một lần chạy và không bao giờ chạy hai lần chồng nhau.
/// Lần đã bắt đầu chạy thì không bị lần hẹn sau hủy.
/// </summary>
public sealed class DebouncedRunner(Func<CancellationToken, Task> run) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly object _lock = new();
    private CancellationTokenSource? _pending;

    /// <summary>Chạy sau <paramref name="delay"/>; hẹn lại thì tính giờ từ đầu. Đang có lần khác chạy thì chờ nó xong rồi chạy.</summary>
    public void Schedule(TimeSpan delay)
    {
        CancellationToken token;
        lock (_lock)
        {
            CancelPending();
            _pending = new CancellationTokenSource();
            token = _pending.Token;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delay, token).ConfigureAwait(false);
                await _gate.WaitAsync(CancellationToken.None).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException)
            {
                return; // Đã hẹn lại, hoặc app đang đóng
            }

            await RunAndReleaseAsync(CancellationToken.None).ConfigureAwait(false);
        });
    }

    /// <summary>Chạy ngay và bỏ lần đang hẹn. Đang có lần khác chạy thì thôi; lần đang hẹn vẫn giữ để không sót thay đổi.</summary>
    public async Task RunNowAsync(CancellationToken ct = default)
    {
        if (!await _gate.WaitAsync(0, ct).ConfigureAwait(false)) return;
        lock (_lock) CancelPending();
        await RunAndReleaseAsync(ct).ConfigureAwait(false);
    }

    private async Task RunAndReleaseAsync(CancellationToken ct)
    {
        try
        {
            await run(ct).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    private void CancelPending()
    {
        _pending?.Cancel();
        _pending?.Dispose();
        _pending = null;
    }

    public void Dispose()
    {
        lock (_lock) CancelPending();
    }
}
