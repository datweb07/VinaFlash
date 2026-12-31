using System.Text.Json;
using Vosk;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <param name="Text">Đúng nguyên văn máy nghe ra, chữ thường, không dấu câu.</param>
/// <param name="Sure">Mức chắc trung bình của từng từ, 0 tới 1.</param>
internal sealed record Heard(string Text, double Sure);

/// <summary>
/// Bộ nhận giọng Vosk chạy ngay trong máy. Mô hình nặng chừng 300 MB bộ nhớ nên chỉ nạp khi người học vào chỗ luyện nói,
/// và nhả ra khi lâu không dùng.
/// </summary>
internal static class VoskEars
{
    private static readonly TimeSpan KeepWarm = TimeSpan.FromMinutes(3);
    private static readonly object Sync = new();
    private static readonly System.Threading.Timer Idle = new(_ => Release());
    private static Task<Model>? _model;
    private static int _using;

    public static string Folder { get; } = Path.Combine(AppContext.BaseDirectory, "speech-en");

    /// <summary>Gói có đủ mô hình và thư viện đi kèm không.</summary>
    public static bool Installed { get; } = File.Exists(Path.Combine(Folder, "am", "final.mdl")) && File.Exists(Path.Combine(AppContext.BaseDirectory, "libvosk.dll"));

    public static bool IsLoaded
    {
        get { lock (Sync) return _model is not null; }
    }

    /// <summary>Nạp sẵn ở luồng phụ. Gọi nhiều lần cũng chỉ nạp một lần.</summary>
    public static Task<Model> WarmAsync()
    {
        lock (Sync)
        {
            if (_using == 0) Idle.Change(KeepWarm, Timeout.InfiniteTimeSpan);
            if (_model is { IsFaulted: false }) return _model;
            return _model = Task.Run(Load);
        }
    }

    /// <summary>
    /// Thư viện viết bằng C++ chỉ mở được đường dẫn không dấu, mà bản EXE hay nằm trong C:\Users\Đạt.
    /// Đứng hẳn vào thư mục mô hình rồi đưa cho nó đường dẫn "." thì tên thư mục có gì cũng được.
    /// </summary>
    private static Model Load()
    {
        // Thư viện toán bên trong giữ sẵn một vùng nhớ lớn cho mỗi nhân của máy, tới lúc tắt app mới trả.
        // Nghe một người nói chỉ cần một luồng. Phải đặt trước lệnh đầu tiên gọi vào thư viện
        Environment.SetEnvironmentVariable("OPENBLAS_NUM_THREADS", "1");
        Vosk.Vosk.SetLogLevel(-1);
        string before = Environment.CurrentDirectory;
        Environment.CurrentDirectory = Folder;
        try
        {
            return new Model(".");
        }
        finally
        {
            Environment.CurrentDirectory = before;
        }
    }

    public static async Task<VoskTurn> ListenAsync(IReadOnlyList<string>? choices)
    {
        lock (Sync)
        {
            _using++;
            Idle.Change(Timeout.Infinite, Timeout.Infinite);
        }

        try
        {
            var model = await WarmAsync().ConfigureAwait(false);
            return new VoskTurn(choices is null
                ? new VoskRecognizer(model, Microphone.Rate)
                : new VoskRecognizer(model, Microphone.Rate, JsonSerializer.Serialize(choices.Select(c => c.ToLowerInvariant()).Append(VoskTurn.Unknown))));
        }
        catch
        {
            Done();
            throw;
        }
    }

    internal static void Done()
    {
        lock (Sync)
        {
            if (--_using == 0) Idle.Change(KeepWarm, Timeout.InfiniteTimeSpan);
        }
    }

    private static void Release()
    {
        lock (Sync)
        {
            if (_using > 0 || _model is not { IsCompletedSuccessfully: true } ready) return;
            _model = null;
            ready.Result.Dispose();
        }
    }
}

/// <summary>Một lượt nghe.</summary>
internal sealed class VoskTurn : IDisposable
{
    /// <summary>Chữ Vosk trả về cho một từ nằm ngoài danh sách được chọn.</summary>
    public const string Unknown = "[unk]";

    private readonly VoskRecognizer _ears;
    private readonly List<(string Word, double Sure)> _words = [];
    private bool _done;

    public VoskTurn(VoskRecognizer ears)
    {
        _ears = ears;
        _ears.SetWords(true);
    }

    /// <summary>Mọi chữ nghe ra tới lúc này, kể cả đoạn chưa chắc.</summary>
    public string TextSoFar { get; private set; } = string.Empty;

    /// <summary>Số chữ đang nghe ra, chưa cần chắc.</summary>
    public int WordsSoFar { get; private set; }

    public void Hear(short[] frame)
    {
        if (_ears.AcceptWaveform(frame, frame.Length))
        {
            Keep(_ears.Result());
            WordsSoFar = _words.Count;
            TextSoFar = Kept;
            return;
        }

        using var partial = JsonDocument.Parse(_ears.PartialResult());
        string text = partial.RootElement.TryGetProperty("partial", out var said) ? said.GetString() ?? "" : "";
        WordsSoFar = _words.Count + text.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        TextSoFar = $"{Kept} {text}".Trim();
    }

    private string Kept => string.Join(' ', _words.Select(w => w.Word));

    public Heard Finish()
    {
        Keep(_ears.FinalResult());
        return new Heard(string.Join(' ', _words.Select(w => w.Word)), _words.Count == 0 ? 0 : _words.Average(w => w.Sure));
    }

    private void Keep(string json)
    {
        using var result = JsonDocument.Parse(json);
        if (!result.RootElement.TryGetProperty("result", out var words)) return;
        foreach (var word in words.EnumerateArray()) _words.Add((word.GetProperty("word").GetString()!, word.GetProperty("conf").GetDouble()));
    }

    public void Dispose()
    {
        if (_done) return;
        _done = true;
        _ears.Dispose();
        VoskEars.Done();
    }
}
