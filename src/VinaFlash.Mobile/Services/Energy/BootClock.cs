using VinaFlash.Application.Energy;

namespace VinaFlash.Mobile.Services.Energy;

public sealed class BootClock : IBootClock
{
#if ANDROID
    public long Milliseconds => Android.OS.SystemClock.ElapsedRealtime(); // tính cả lúc máy ngủ
#else
    public long Milliseconds => Environment.TickCount64;
#endif
}
