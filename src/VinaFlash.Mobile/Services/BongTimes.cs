using System.Diagnostics;
using VinaFlash.Application.AiTutor;

namespace VinaFlash.Mobile.Services;

/// <summary>Mốc thời gian của một lượt nói với Bông, chỉ ghi ở bản thử để biết chậm ở chặng nào.</summary>
internal static class BongTimes
{
    private static long _tapped;

    /// <summary>Vừa bấm Gửi.</summary>
    [Conditional("VF_DEV"), Conditional("VF_LAB")]
    public static void Tapped()
    {
        _tapped = Stopwatch.GetTimestamp();
        Write("send 0");
    }

    /// <summary>Bấm Gửi tới lúc này.</summary>
    [Conditional("VF_DEV"), Conditional("VF_LAB")]
    public static void Since(string what) => Note(what, _tapped);

    [Conditional("VF_DEV"), Conditional("VF_LAB")]
    public static void Note(string what, long since) => Write(FormattableString.Invariant($"{what} {Stopwatch.GetElapsedTime(since).TotalMilliseconds:0}"));

    [Conditional("VF_DEV"), Conditional("VF_LAB")]
    public static void Server(AiTurnTimings? at)
    {
        if (at is not null) Write($"server model={at.Model} tries={at.Tries} asked={at.AskedMs} text={at.FirstTextMs} say={at.FirstSayMs} total={at.TotalMs}");
    }

    /// <summary>Từng nhịp của bộ nghe.</summary>
    [Conditional("VF_DEV"), Conditional("VF_LAB")]
    public static void Ears(string what) => Write("ears " + what);

    private static void Write(string line)
    {
#if ANDROID
        Android.Util.Log.Info("BongTimes", line);
#else
        if (Environment.GetEnvironmentVariable("VF_BONG_LOG") is { Length: > 0 } file) File.AppendAllText(file, $"{DateTime.Now:HH:mm:ss.fff} {line}{Environment.NewLine}");
#endif
    }
}
