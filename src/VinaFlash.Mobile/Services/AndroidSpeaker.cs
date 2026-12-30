#if ANDROID
using Android.OS;
using Android.Speech.Tts;
using VinaFlash.Application.Effects;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Gọi thẳng bộ đọc của Android vì bản của MAUI không cho biết đang đọc tới chữ nào.
/// Khởi tạo hỏng thì <see cref="ReadyAsync"/> trả false và nơi gọi dùng lại bản của MAUI.
/// </summary>
internal sealed class AndroidSpeaker : UtteranceProgressListener, Android.Speech.Tts.TextToSpeech.IOnInitListener
{
    // Bộ đọc hỏng giữa chừng có thể không bao giờ báo xong; không để hiệu ứng âm thanh bị giữ im lặng mãi
    private static readonly TimeSpan Longest = TimeSpan.FromSeconds(45);

    private readonly TaskCompletionSource<bool> _ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Android.Speech.Tts.TextToSpeech _engine;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Utterance> _waiting = new();
    private volatile Utterance? _now;
    private int _lastId;
    private float _pitch;

    /// <summary>Một câu đang chờ hoặc đang đọc.</summary>
    private sealed class Utterance(Action? started, Action<int, int>? word)
    {
        public TaskCompletionSource Done { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public Action? Started => started;
        public Action<int, int>? Word => word;
        public MouthTrack Mouth { get; } = new();
        public long StartedAt;
    }

    public AndroidSpeaker() => _engine = new Android.Speech.Tts.TextToSpeech(Android.App.Application.Context, this);

    /// <summary>Bộ đọc của máy đã sẵn sàng chưa. Chờ quá lâu thì coi như không có để nơi gọi dùng cách khác.</summary>
    public async Task<bool> ReadyAsync(CancellationToken ct)
    {
        await Task.WhenAny(_ready.Task, Task.Delay(TimeSpan.FromSeconds(4), ct)).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return _ready.Task.IsCompletedSuccessfully && _ready.Task.Result;
    }

    public void OnInit(OperationResult status)
    {
        // Kiểu dựng gọi lại có thể tới trước khi hàm dựng gán xong _engine, nên chỉ ghi nhận kết quả ở đây
        _ready.TrySetResult(status == OperationResult.Success);
    }

    /// <summary>Miệng nên mở bao nhiêu lúc này, tính từ âm thanh bộ đọc đưa ra; null là bộ đọc không đưa.</summary>
    public double? MouthNow => _now is { StartedAt: > 0 } now ? now.Mouth.At(System.Diagnostics.Stopwatch.GetElapsedTime(now.StartedAt).TotalMilliseconds) : null;

    /// <summary>Chọn giọng. Trả false nếu máy không có giọng cho ngôn ngữ này.</summary>
    public bool Use(string languageCode, float rate, float pitch)
    {
        using var locale = Java.Util.Locale.ForLanguageTag(languageCode);
        if (_engine.SetLanguage(locale) is LanguageAvailableResult.MissingData or LanguageAvailableResult.NotSupported) return false;
        _engine.SetOnUtteranceProgressListener(this);
        _engine.SetSpeechRate(rate);
        _engine.SetPitch(_pitch = pitch);
        return true;
    }

    /// <summary>
    /// Bộ đọc của Google chỉ nạp giọng khi có câu đầu tiên, máy yếu mất 7 giây, và mỗi kiểu cao độ là một bộ giọng phải nạp riêng.
    /// Cho đọc trước một tiếng ở âm lượng 0 bằng đúng cao độ sắp dùng.
    /// </summary>
    public async Task WarmAsync(float rate, float pitch)
    {
        if (!await ReadyAsync(CancellationToken.None).ConfigureAwait(false) || _pitch == pitch || !Use("en-US", rate, pitch)) return;
        using var silent = new Bundle();
        silent.PutFloat(Android.Speech.Tts.TextToSpeech.Engine.KeyParamVolume, 0);
        _engine.Speak("Hi", QueueMode.Add, silent, "vf-warm");
    }

    /// <summary>Đọc và báo vị trí từng từ. Trả false nếu máy không có giọng cho ngôn ngữ này.</summary>
    public async Task<bool> SpeakAsync(string text, string languageCode, float rate, float pitch, Action<int, int> word, CancellationToken ct)
    {
        if (!Use(languageCode, rate, pitch) || Queue(text, flush: true, null, word) is not { } done) return false;
        await WaitAsync(done, ct).ConfigureAwait(false);
        return true;
    }

    /// <summary>Đưa một câu vào hàng. <paramref name="flush"/> là bỏ mọi câu đang chờ. Trả null nếu bộ đọc từ chối.</summary>
    public Task? Queue(string text, bool flush, Action? started, Action<int, int>? word)
    {
        string id = $"vf{Interlocked.Increment(ref _lastId)}";
        var line = _waiting[id] = new Utterance(started, word);
        if (_engine.Speak(text, flush ? QueueMode.Flush : QueueMode.Add, (Bundle?)null, id) != OperationResult.Error) return line.Done.Task;
        _waiting.TryRemove(id, out _);
        return null;
    }

    /// <summary>Chờ đọc xong; bị ngắt thì dừng ngay, trừ khi câu mới đã chen vào.</summary>
    public async Task WaitAsync(Task done, CancellationToken ct)
    {
        int mine = Volatile.Read(ref _lastId);
        try
        {
            await done.WaitAsync(Longest, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is System.OperationCanceledException or TimeoutException)
        {
            if (mine == Volatile.Read(ref _lastId)) _engine.Stop();
            ct.ThrowIfCancellationRequested();
        }
    }

    public void Stop() => _engine.Stop();

    public override void OnStart(string? utteranceId)
    {
        if (utteranceId is null || !_waiting.TryGetValue(utteranceId, out var line)) return;
        line.StartedAt = System.Diagnostics.Stopwatch.GetTimestamp();
        _now = line;
        line.Started?.Invoke();
    }

    public override void OnBeginSynthesis(string? utteranceId, int sampleRateInHz, Android.Media.Encoding audioFormat, int channelCount)
    {
        if (audioFormat == Android.Media.Encoding.Pcm16bit && utteranceId is not null && _waiting.TryGetValue(utteranceId, out var line)) line.Mouth.Start(sampleRateInHz, channelCount);
    }

    public override void OnAudioAvailable(string? utteranceId, byte[]? audio)
    {
        if (audio is not null && utteranceId is not null && _waiting.TryGetValue(utteranceId, out var line)) line.Mouth.Add(audio);
    }

    public override void OnRangeStart(string? utteranceId, int start, int end, int frame)
    {
        if (utteranceId is not null && _waiting.TryGetValue(utteranceId, out var line)) line.Word?.Invoke(start, end - start);
    }

    public override void OnDone(string? utteranceId) => Finish(utteranceId);

    public override void OnStop(string? utteranceId, bool interrupted) => Finish(utteranceId);

    [Obsolete("Android gọi hàm này trên máy cũ")]
    public override void OnError(string? utteranceId) => Finish(utteranceId);

    private void Finish(string? utteranceId)
    {
        if (utteranceId is null || !_waiting.TryRemove(utteranceId, out var line)) return;
        if (_now == line) _now = null;
        line.Done.TrySetResult();
    }
}
#endif
