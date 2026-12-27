using VinaFlash.Application.Energy;

namespace VinaFlash.Mobile.Services.Energy;

public sealed class BootClock : IBootClock
{
#if ANDROID
    public long Milliseconds => Android.OS.SystemClock.ElapsedRealtime(); // tính cả lúc máy ngủ
#elif VF_APPLE
    // Environment.TickCount64 trên iPhone và Mac đứng lại khi máy ngủ
    private const int MonotonicRaw = 4;

    [System.Runtime.InteropServices.DllImport("/usr/lib/libSystem.dylib", EntryPoint = "clock_gettime_nsec_np")]
    private static extern ulong Nanoseconds(int clock);

    public long Milliseconds => (long)(Nanoseconds(MonotonicRaw) / 1_000_000);
#else
    public long Milliseconds => Environment.TickCount64;
#endif
}
