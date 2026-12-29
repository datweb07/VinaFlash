using System.Runtime.InteropServices;
using System.Text.Json;
using VinaFlash.Application.Speaking;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>
/// Chỉ có trong bản thử, khi đặt VF_MIC_DUMP: ghi lại tiếng micro thu được và số đo của từng lượt để đối chiếu với câu đã phát.
/// Bản gửi người dùng không có đoạn mã này và không bao giờ lưu tiếng.
/// </summary>
internal sealed class SpeechProbe
{
#if VF_DEV || VF_LAB
    private readonly string _folder;
    private readonly List<short> _sound = [];
    private readonly DateTimeOffset _opened = DateTimeOffset.Now;

    private SpeechProbe(string folder) => _folder = folder;

    public static SpeechProbe? Start() => Environment.GetEnvironmentVariable("VF_MIC_DUMP") is { Length: > 0 } folder ? new SpeechProbe(folder) : null;

    public void Frame(short[] frame, TimeSpan at)
    {
        _sound.AddRange(frame);
        if (Environment.GetEnvironmentVariable("VF_MIC") == "lost" && at > TimeSpan.FromSeconds(1.5)) throw new MicException(MicProblem.Lost, "VF_MIC");
    }

    public void Save(Heard heard, SpeechEndpointer ends, ListenEnd end, SpeechRecognitionResult result)
    {
        var done = DateTimeOffset.Now;
        string name = _opened.ToString("HHmmssfff");
        File.WriteAllBytes(Path.Combine(_folder, name + ".pcm"), MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(_sound)).ToArray());
        File.AppendAllText(Path.Combine(_folder, "turns.jsonl"), JsonSerializer.Serialize(new
        {
            name, opened = _opened.ToUnixTimeMilliseconds(), done = done.ToUnixTimeMilliseconds(), text = heard.Text, sure = Math.Round(heard.Sure, 3), end = end.ToString(), code = result.ErrorCode,
            seconds = ends.Elapsed.TotalSeconds, lastVoice = ends.LastVoice.TotalSeconds, floor = Math.Round(ends.Floor, 1), peak = Math.Round(ends.Peak, 1)
        }) + "\n");
    }
#else
    public static SpeechProbe? Start() => null;

    public void Frame(short[] frame, TimeSpan at)
    {
    }

    public void Save(Heard heard, SpeechEndpointer ends, ListenEnd end, SpeechRecognitionResult result)
    {
    }
#endif
}
