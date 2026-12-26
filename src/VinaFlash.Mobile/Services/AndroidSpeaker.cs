#if ANDROID
using Android.OS;
using Android.Speech.Tts;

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
    private readonly object _sync = new();
    private (string Id, TaskCompletionSource Done, Action<int, int> Word)? _current;
    private int _lastId;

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

    /// <summary>Đọc và báo vị trí từng từ. Trả false nếu máy không có giọng cho ngôn ngữ này.</summary>
    public async Task<bool> SpeakAsync(string text, string languageCode, float rate, float pitch, Action<int, int> word, CancellationToken ct)
    {
        using var locale = Java.Util.Locale.ForLanguageTag(languageCode);
        if (_engine.SetLanguage(locale) is LanguageAvailableResult.MissingData or LanguageAvailableResult.NotSupported) return false;
        _engine.SetOnUtteranceProgressListener(this);
        _engine.SetSpeechRate(rate);
        _engine.SetPitch(pitch);

        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        string id = $"vf{Interlocked.Increment(ref _lastId)}";
        lock (_sync) _current = (id, done, word);
        if (_engine.Speak(text, QueueMode.Flush, (Bundle?)null, id) == OperationResult.Error) return false;
        try
        {
            await done.Task.WaitAsync(Longest, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is System.OperationCanceledException or TimeoutException)
        {
            // Câu mới đã chen vào thì để nó đọc, chỉ dừng khi câu này còn là câu cuối
            lock (_sync)
            {
                if (_current?.Id == id) _engine.Stop();
            }
        }

        return true;
    }

    public override void OnStart(string? utteranceId)
    {
    }

    public override void OnRangeStart(string? utteranceId, int start, int end, int frame)
    {
        Action<int, int>? word;
        lock (_sync) word = _current is { } now && now.Id == utteranceId ? now.Word : null;
        word?.Invoke(start, end - start);
    }

    public override void OnDone(string? utteranceId) => Finish(utteranceId);

    public override void OnStop(string? utteranceId, bool interrupted) => Finish(utteranceId);

    [Obsolete("Android gọi hàm này trên máy cũ")]
    public override void OnError(string? utteranceId) => Finish(utteranceId);

    private void Finish(string? utteranceId)
    {
        TaskCompletionSource? done;
        lock (_sync) done = _current is { } now && now.Id == utteranceId ? now.Done : null;
        done?.TrySetResult();
    }
}
#endif
