using Microsoft.Maui.Dispatching;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Lỗi ném ra từ một việc nằm trong hàng đợi giao diện, kể cả phần sau <c>await</c>, làm WinUI tắt app ngay
/// mà không báo cho Application.UnhandledException lẫn AppDomain.UnhandledException. Không bọc ở đây thì
/// app "tự đóng không rõ lý do" và không có báo cáo nào. Chỉ ghi lại rồi để lỗi đi tiếp, không giấu lỗi.
/// </summary>
internal static class CrashWatch
{
    /// <summary>Gọi ở luồng giao diện, trước khi MAUI dựng app.</summary>
    public static void Start()
    {
        if (SynchronizationContext.Current is { } context and not Context) SynchronizationContext.SetSynchronizationContext(new Context(context));
        DispatcherProvider.SetCurrent(new Provider());
    }

    private static bool Note(Exception error)
    {
        CrashReports.Save(error, "windows-queue");
        return false;
    }

    private static Action Watched(Action action) => () =>
    {
        try
        {
            action();
        }
        catch (Exception ex) when (Note(ex))
        {
            // Note luôn trả false: lỗi đi tiếp như cũ, còn nguyên chỗ phát sinh
        }
    };

    private sealed class Context(SynchronizationContext inner) : SynchronizationContext
    {
        public override void Post(SendOrPostCallback d, object? state) => inner.Post(_ => Watched(() => d(state))(), null);
        public override void Send(SendOrPostCallback d, object? state) => inner.Send(d, state);
        public override SynchronizationContext CreateCopy() => new Context(inner.CreateCopy());
    }

    private sealed class Provider : IDispatcherProvider
    {
        private readonly DispatcherProvider _inner = new();
        [ThreadStatic] private static Queue? _mine;

        public IDispatcher? GetForCurrentThread() => _mine ??= _inner.GetForCurrentThread() is { } inner ? new Queue(inner) : null;
    }

    private sealed class Queue(IDispatcher inner) : IDispatcher
    {
        public bool IsDispatchRequired => inner.IsDispatchRequired;
        public bool Dispatch(Action action) => inner.Dispatch(Watched(action));
        public bool DispatchDelayed(TimeSpan delay, Action action) => inner.DispatchDelayed(delay, Watched(action));
        public IDispatcherTimer CreateTimer() => new Timer(inner.CreateTimer());
    }

    private sealed class Timer : IDispatcherTimer
    {
        private readonly IDispatcherTimer _inner;

        public Timer(IDispatcherTimer inner)
        {
            _inner = inner;
            inner.Tick += (_, e) => Watched(() => Tick?.Invoke(this, e))();
        }

        public TimeSpan Interval { get => _inner.Interval; set => _inner.Interval = value; }
        public bool IsRepeating { get => _inner.IsRepeating; set => _inner.IsRepeating = value; }
        public bool IsRunning => _inner.IsRunning;
        public event EventHandler? Tick;
        public void Start() => _inner.Start();
        public void Stop() => _inner.Stop();
    }
}
