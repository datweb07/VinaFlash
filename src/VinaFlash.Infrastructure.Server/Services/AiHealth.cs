namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Nhà cung cấp AI thật có đang chạy không. Hỏng liên tục thì ngừng bán Max cho tới khi có một lượt thành công hoặc hết giờ nghỉ.</summary>
public static class AiHealth
{
    public const int FailuresToStop = 5;
    private static readonly TimeSpan StopFor = TimeSpan.FromMinutes(15);

    private static int _failures;
    private static long _lastFailureTicks;

    public static void Record(bool success)
    {
        if (success)
        {
            Interlocked.Exchange(ref _failures, 0);
            return;
        }

        Interlocked.Exchange(ref _lastFailureTicks, Environment.TickCount64);
        Interlocked.Increment(ref _failures);
    }

    public static bool IsFailing => Volatile.Read(ref _failures) >= FailuresToStop
        && Environment.TickCount64 - Interlocked.Read(ref _lastFailureTicks) < StopFor.TotalMilliseconds;
}
