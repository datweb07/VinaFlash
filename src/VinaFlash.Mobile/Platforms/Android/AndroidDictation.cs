using Android.Content;
using Android.OS;
using Android.Speech;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>
/// Nghe liên tục khi trò chuyện. Bộ nghe của Android tự ngắt khi người nói ngừng nghĩ, nên ở đây mở lại và nối tiếp,
/// giữ mọi chữ đã nghe. Im hai lần liền thì đóng micro và chờ bấm Gửi, không để máy kêu bíp mãi.
/// Mọi lệnh gọi bộ nghe phải chạy trên luồng giao diện.
/// </summary>
internal sealed class AndroidDictation : Java.Lang.Object, IRecognitionListener
{
    private const int QuietRounds = 2, MostRetries = 3;

    /// <summary>Đọc dở câu mà ngừng: chờ thêm chừng này, không nói tiếp thì chấm phần đã đọc.</summary>
    private const int MoreWords = 2500;

    /// <summary>
    /// Bấm Gửi rồi thì chờ kết quả cuối chừng này kể từ chữ mới nhất, lâu hơn thì dùng chữ đang hiện.
    /// Đoạn đang nói chưa hiện chữ nào thì chờ tới <see cref="FirstWords"/>: bấm ngay khi vừa dứt lời là lúc bộ nghe chưa kịp trả gì, bỏ sớm là mất cả câu.
    /// Nói đã lâu mà mới ra vài chữ (dưới một chữ mỗi giây) là chữ đang về chậm: chờ tới <see cref="SlowWords"/>.
    /// Đoạn trước đã xong mà đoạn này chưa ai nói gì thì gần như không phải chờ.
    /// </summary>
    private const int LastWords = 600, SlowWords = 2000, FirstWords = 4000, NothingNew = 150, MostWait = 5000;

    private readonly Dictation _how;
    private readonly HeardSoFar _heard = new();
    private readonly TaskCompletionSource<SpeechRecognitionResult> _done = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly long _until;
    private SpeechRecognizer? _ears;
    private bool _finishing, _resting, _opened, _listening;

    /// <summary>Đoạn này đã có tiếng nói; đã có tiếng nói mà chưa ra chữ nào.</summary>
    private bool _begun, _wordless;

    /// <summary>Đoạn này bắt đầu có tiếng nói lúc nào, dài bao lâu, ra được mấy chữ.</summary>
    private long _begunAt, _spokeFor;
    private int _words;
    private int _quiet, _retries, _round;
    private string _shown = string.Empty;
    private long _toldAt;

    public AndroidDictation(Dictation how)
    {
        _how = how;
        _until = System.Environment.TickCount64 + (long)how.Limit.TotalMilliseconds;
    }

    public async Task<SpeechRecognitionResult> RunAsync(CancellationToken ct)
    {
        using var stop = ct.Register(() => _done.TrySetResult(new SpeechRecognitionResult(false, string.Empty, "CANCELLED", AppStrings.DaDungNghe)));
        try
        {
            await MainThread.InvokeOnMainThreadAsync(Open);
            // Đọc câu cho sẵn thì có đồng hồ đếm ngược: hết giờ là chấm phần đã đọc
            if (_how.ExpectedWords > 0 && await Task.WhenAny(_done.Task, Task.Delay(_how.Limit, ct)) != _done.Task) Finish();
            return await _done.Task;
        }
        finally
        {
            await MainThread.InvokeOnMainThreadAsync(Close);
        }
    }

    /// <summary>Bấm Gửi: lấy nốt chữ cuối rồi trả về ngay.</summary>
    public void Finish() => MainThread.BeginInvokeOnMainThread(() => Services.Safely.Run(FinishAsync));

    private async Task FinishAsync()
    {
        if (_finishing || _done.Task.IsCompleted) return;
        _finishing = true;
        if (_begun && _spokeFor == 0) _spokeFor = System.Environment.TickCount64 - _begunAt;
        if (!_listening)
        {
            Complete();
            return;
        }

        try
        {
            _ears?.StopListening();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }

        long asked = System.Environment.TickCount64;
        while (!_done.Task.IsCompleted)
        {
            long now = System.Environment.TickCount64, quiet = now - Math.Max(asked, _toldAt);
            int patience = _wordless || _heard.Text.Length == 0 ? FirstWords : !_begun ? NothingNew : _words * 1000L < _spokeFor ? SlowWords : LastWords;
            if (quiet >= patience || now - asked >= MostWait) break;
            await Task.WhenAny(_done.Task, Task.Delay(50));
        }

        Complete();
    }

    private void Open()
    {
        if (_done.Task.IsCompleted) return;
        Close();
        _ears = SpeechRecognizer.CreateSpeechRecognizer(global::Android.App.Application.Context);
        if (_ears is null)
        {
            _done.TrySetResult(new SpeechRecognitionResult(false, string.Empty, "SPEECH_SERVICE_UNAVAILABLE", AppStrings.ThietBiChuaBatDichVu));
            return;
        }

        _ears.SetRecognitionListener(this);
        Listen();
    }

    private void Listen()
    {
        if (_done.Task.IsCompleted || _ears is null) return;
        using var ask = new Intent(RecognizerIntent.ActionRecognizeSpeech);
        ask.PutExtra(RecognizerIntent.ExtraLanguageModel, RecognizerIntent.LanguageModelFreeForm);
        ask.PutExtra(RecognizerIntent.ExtraLanguage, _how.Locale);
        ask.PutExtra(RecognizerIntent.ExtraLanguagePreference, _how.Locale);
        ask.PutExtra(RecognizerIntent.ExtraPartialResults, true);
        ask.PutExtra(RecognizerIntent.ExtraMaxResults, 1);
        // Máy nào chịu nghe lời thì đỡ phải mở lại nhiều lần; máy khác bỏ qua
        if (!_how.UntilPause) ask.PutExtra(RecognizerIntent.ExtraSpeechInputCompleteSilenceLengthMillis, 4000L);
        _listening = true;
        _begun = _wordless = false;
        (_words, _spokeFor) = (0, 0);
        _ears.StartListening(ask);
    }

    private void Close()
    {
        _listening = false;
        var ears = _ears;
        _ears = null;
        if (ears is null) return;
        try
        {
            ears.Cancel();
            ears.Destroy();
            ears.Dispose();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex);
        }
    }

    private void Complete()
    {
        _heard.Keep();
        string text = _heard.Text;
        _done.TrySetResult(text.Length > 0
            ? new SpeechRecognitionResult(true, text)
            : new SpeechRecognitionResult(false, string.Empty, "NO_MATCH", AppStrings.KhongNgheThayGiongNoiHay));
    }

    /// <summary>Hết một đoạn: xong hẳn, nghỉ chờ bấm Gửi, hay nghe tiếp.</summary>
    private void Next(bool heardSomething)
    {
        _listening = _wordless = false;
        _quiet = heardSomething ? 0 : _quiet + 1;
        _retries = heardSomething ? 0 : _retries;
        if (!_finishing && heardSomething && _how.UntilPause && _how.StillShort(_heard.Text) && System.Environment.TickCount64 < _until)
        {
            Listen();
            Services.Safely.Run(GiveUpWaitingAsync);
            return;
        }

        if (_finishing || (_how.UntilPause && _heard.Text.Length > 0))
        {
            Complete();
            return;
        }

        if (_quiet >= QuietRounds || System.Environment.TickCount64 >= _until || (_how.UntilPause && _quiet > 0))
        {
            if (_heard.Text.Length == 0 || _how.UntilPause) Complete();
            else Rest();
            return;
        }

        Listen();
    }

    private async Task GiveUpWaitingAsync()
    {
        int round = ++_round;
        await Task.Delay(MoreWords);
        if (round == _round && _listening && !_begun && !_finishing) Complete();
    }

    private void Rest()
    {
        if (_resting) return;
        _resting = true;
        Close();
        _how.OnLevel?.Invoke(0);
        _how.OnRest?.Invoke();
    }

    private void Tell()
    {
        string text = _heard.Text;
        if (text.Length == 0 || text == _shown) return;
        _toldAt = System.Environment.TickCount64;
        _how.OnText?.Invoke(_shown = text);
    }

    private static string? First(Bundle? results) => results?.GetStringArrayList(SpeechRecognizer.ResultsRecognition) is { Count: > 0 } found ? found[0] : null;

    public void OnReadyForSpeech(Bundle? @params)
    {
        Services.BongTimes.Ears("ready");
        if (_opened) return;
        _opened = true;
        _how.OnOpen?.Invoke();
    }

    public void OnRmsChanged(float rmsdB) => _how.OnLevel?.Invoke(Math.Clamp((rmsdB + 2) / 12.0, 0.05, 1));

    public void OnPartialResults(Bundle? partialResults)
    {
        Services.BongTimes.Ears($"partial {First(partialResults)}");
        string? now = First(partialResults);
        if (!string.IsNullOrWhiteSpace(now))
        {
            _wordless = false;
            _words = now.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length;
        }

        _heard.Hear(now);
        Tell();
    }

    public void OnResults(Bundle? results)
    {
        string before = _heard.Text;
        string? last = First(results);
        Services.BongTimes.Ears($"results {last}");
        _heard.Keep(last);
        Tell();
        Next(!string.IsNullOrWhiteSpace(last) || before.Length > 0 && _quiet == 0);
    }

    public void OnError(SpeechRecognizerError error)
    {
        bool had = _heard.Text.Length > 0;
        Services.BongTimes.Ears($"error {error}");
        _heard.Keep();
        switch (error)
        {
            case SpeechRecognizerError.NoMatch or SpeechRecognizerError.SpeechTimeout:
                Next(false);
                break;
            case SpeechRecognizerError.InsufficientPermissions:
                _listening = false;
                _done.TrySetResult(new SpeechRecognitionResult(false, string.Empty, "MICROPHONE_PERMISSION_DENIED", AppStrings.UngDungChuaDuocCapQuyen));
                break;
            case SpeechRecognizerError.Client or SpeechRecognizerError.RecognizerBusy or (SpeechRecognizerError)11 when !_finishing && _retries < MostRetries:
                // Bộ nghe còn bận nhả lượt trước, hoặc vừa rớt khỏi dịch vụ của máy: mở lại từ đầu
                _retries++;
                _listening = false;
                Services.Safely.Run(ReopenAsync);
                break;
            default:
                _listening = false;
                if (had && !_finishing && !_how.UntilPause) Rest();
                else if (had) Complete();
                else
                {
                    bool network = error is SpeechRecognizerError.Network or SpeechRecognizerError.NetworkTimeout or SpeechRecognizerError.Server;
                    _done.TrySetResult(new SpeechRecognitionResult(false, string.Empty, network ? "SPEECH_NETWORK" : error.ToString(), network ? AppStrings.NhanDangGiongNoiTrenMay : AppStrings.KhongTheNhanDangGiongNoi));
                }

                break;
        }
    }

    private async Task ReopenAsync()
    {
        await Task.Delay(150 * _retries);
        if (!_finishing) Open();
    }

    public void OnBeginningOfSpeech()
    {
        Services.BongTimes.Ears("begin");
        _begun = _wordless = true;
        _begunAt = System.Environment.TickCount64;
    }

    public void OnBufferReceived(byte[]? buffer)
    {
    }

    public void OnEndOfSpeech()
    {
        Services.BongTimes.Ears("end");
        if (_begun && _spokeFor == 0) _spokeFor = System.Environment.TickCount64 - _begunAt;
        _how.OnLevel?.Invoke(0.05);
    }

    public void OnEvent(int eventType, Bundle? @params)
    {
    }
}
