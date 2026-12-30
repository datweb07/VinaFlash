namespace VinaFlash.Mobile.Services;

/// <summary>
/// Trang vừa đóng trên Android có một nửa nằm bên Java, nên mỗi lần dọn bộ nhớ chỉ gỡ được một lớp và rác dồn lại vài MB mỗi trang.
/// Dọn sẵn vào lúc người học không thấy: khi app xuống nền, hoặc khi đang đứng yên ở tab chính mà rác đã quá nhiều.
/// </summary>
internal static class Tidying
{
    // Một lượt dọn làm app đứng khoảng một giây trên máy yếu, nên khi đang dùng thì chỉ dọn lúc thật sự cần
    private const long TooMuch = 100L << 20;
    private static readonly TimeSpan Idle = TimeSpan.FromSeconds(2);

    private static CancellationTokenSource? _pending;

    /// <summary>App xuống nền: dọn đủ ba lớp. Mở lại giữa chừng thì thôi.</summary>
    public static void WhenHidden() => Schedule(TimeSpan.FromSeconds(1), 0, 3);

    /// <summary>Vừa về một tab chính. Rời đi trước khi hết hai giây thì bỏ.</summary>
    public static void WhenAtRest() => Schedule(Idle, TooMuch, 2);

    public static void Cancel() => Interlocked.Exchange(ref _pending, null)?.Cancel();

    private static void Schedule(TimeSpan wait, long above, int passes)
    {
        if (!OperatingSystem.IsAndroid()) return;
        var mine = new CancellationTokenSource();
        Interlocked.Exchange(ref _pending, mine)?.Cancel();
        _ = Task.Run(async () =>
        {
            for (int i = 0; i < passes; i++)
            {
                await Task.Delay(wait, mine.Token);
                if (GC.GetTotalMemory(false) < above) return;
                GC.Collect();
            }
        }, mine.Token);
    }
}
