namespace VinaFlash.Application.Speaking;

public enum ListenEnd
{
    /// <summary>Còn đang nghe.</summary>
    None,
    /// <summary>Đã nói rồi im: người học nói xong.</summary>
    Finished,
    /// <summary>Hết giờ mà vẫn còn tiếng.</summary>
    TimeUp,
    /// <summary>Hết giờ mà chưa có tiếng nào nổi lên khỏi nền.</summary>
    Silence
}

/// <summary>
/// Biết lúc nào người học nói xong, chỉ dựa vào độ to và việc máy còn nghe ra thêm chữ hay không.
/// Không dính tới micro hay bộ nhận giọng nên thử được bằng số.
/// </summary>
public sealed class SpeechEndpointer(TimeSpan limit)
{
    /// <summary>Im bao lâu thì coi là nói xong. Người mới học hay ngừng giữa câu nên không để ngắn hơn.</summary>
    public static readonly TimeSpan Pause = TimeSpan.FromSeconds(1.2);

    /// <summary>Phòng ồn thì độ to không bao giờ xuống: máy không nghe ra thêm chữ nào trong chừng này cũng là xong. Phải dài hơn một lần ngừng để nghĩ cộng thời gian máy nhận ra chữ kế tiếp.</summary>
    private static readonly TimeSpan NoNewWords = TimeSpan.FromSeconds(1.8);

    /// <summary>Dưới mức này coi như không có tiếng gì, dBFS. Micro vừa mở hoặc đang bị tắt tiếng thì nằm ở đây.</summary>
    public const double Quietest = -75;

    private const double SpeechAbove = 9, LeastSpeech = -52, StillSpeaking = 5, BelowPeak = 22;
    private const int LoudFramesToStart = 4;

    private TimeSpan _now, _lastVoice, _lastWords;
    private double _floor = double.NaN, _peak = Quietest;
    private int _loud, _words;

    /// <summary>Tiếng nền ước lượng, dBFS.</summary>
    public double Floor => double.IsNaN(_floor) ? Quietest : _floor;

    /// <summary>Khung to nhất từ lúc mở micro, dBFS.</summary>
    public double Peak => _peak;

    public bool HeardVoice { get; private set; }

    public TimeSpan Elapsed => _now;

    /// <summary>Lúc nghe thấy tiếng nói lần cuối, tính từ khi mở micro.</summary>
    public TimeSpan LastVoice => _lastVoice;

    /// <param name="samples">Một khung tiếng 16 bit, chừng 20 tới 50 ms.</param>
    /// <param name="length">Khung đó dài bao lâu.</param>
    /// <param name="wordsSoFar">Số chữ máy đang nghe ra, chưa cần chắc.</param>
    public ListenEnd Push(ReadOnlySpan<short> samples, TimeSpan length, int wordsSoFar) => Push(Decibels(samples), length, wordsSoFar);

    public ListenEnd Push(double level, TimeSpan length, int wordsSoFar)
    {
        _now += length;
        _peak = Math.Max(_peak, level);
        // Nền tụt nhanh, dâng chậm: tiếng nói không kéo nền lên theo nó
        _floor = double.IsNaN(_floor) ? Math.Min(level, -50) : level < _floor ? _floor * 0.6 + level * 0.4 : _floor + 1.5 * length.TotalSeconds;

        bool loud = level > Math.Max(_floor + SpeechAbove, LeastSpeech);
        _loud = loud ? _loud + 1 : 0;
        if (_loud >= LoudFramesToStart) HeardVoice = true;
        if (level > Math.Max(_floor + StillSpeaking, _peak - BelowPeak)) _lastVoice = _now;
        if (wordsSoFar != _words) (_words, _lastWords) = (wordsSoFar, _now);

        if (HeardVoice && _now - _lastVoice >= Pause) return ListenEnd.Finished;
        if (_words > 0 && _now - _lastWords >= NoNewWords) return ListenEnd.Finished;
        if (_now < limit) return ListenEnd.None;
        return HeardVoice || _words > 0 ? ListenEnd.TimeUp : ListenEnd.Silence;
    }

    /// <summary>Độ to để vẽ sóng âm, 0 tới 1.</summary>
    public static double Meter(double level) => Math.Clamp((level + 55) / 45, 0.05, 1);

    public static double Decibels(ReadOnlySpan<short> samples)
    {
        if (samples.IsEmpty) return Quietest;
        double sum = 0;
        foreach (short s in samples) sum += (double)s * s;
        double rms = Math.Sqrt(sum / samples.Length) / 32768;
        return Math.Max(Quietest, 20 * Math.Log10(rms + 1e-9));
    }
}
