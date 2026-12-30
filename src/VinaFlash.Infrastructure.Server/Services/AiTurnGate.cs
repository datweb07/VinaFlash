using System.Collections.Concurrent;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Mỗi người chỉ một lượt AI đang chạy. Lượt mới chờ lượt cũ dọn xong trong chốc lát rồi mới bị từ chối.</summary>
public sealed class AiTurnGate
{
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(3);
    private readonly ConcurrentDictionary<Guid, byte> _busy = new();

    public async Task<IDisposable?> EnterAsync(Guid userId, CancellationToken ct)
    {
        for (long until = Environment.TickCount64 + (long)Patience.TotalMilliseconds; !_busy.TryAdd(userId, 0);)
        {
            if (Environment.TickCount64 >= until) return null;
            await Task.Delay(40, ct);
        }
        return new Pass(this, userId);
    }

    private sealed class Pass(AiTurnGate gate, Guid userId) : IDisposable
    {
        private int _left;
        public void Dispose()
        {
            if (Interlocked.Exchange(ref _left, 1) == 0) gate._busy.TryRemove(userId, out _);
        }
    }
}
