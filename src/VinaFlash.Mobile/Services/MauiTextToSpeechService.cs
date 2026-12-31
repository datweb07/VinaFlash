using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Services;

public sealed class MauiTextToSpeechService : ITextToSpeechService, IDisposable
{
    private readonly SoundGate gate;

    public MauiTextToSpeechService(SoundGate gate)
    {
        this.gate = gate;
        gate.ListeningStarted += Stop;
    }

    /// <summary>
    /// Bấm "Nghe từ" lần nữa lúc đang đọc thì đọc lại từ đầu. Lệnh mặc định tự khóa nút trong lúc chạy, cú bấm rơi xuống thẻ bên dưới và lật thẻ.
    /// Chỉ mở trên Windows; nền tảng khác giữ cách chạy cũ.
    /// </summary>
#if WINDOWS
    internal const bool CanRestart = true;
#else
    internal const bool CanRestart = false;
#endif

    private readonly object _sync = new();
    private CancellationTokenSource? _activeCts;
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, Locale> _locales = new();
#if ANDROID
    private readonly Lazy<AndroidSpeaker> _android = new();
#elif VF_APPLE
    private readonly Lazy<Platforms.Apple.AppleSpeaker> _apple = new();
#endif

    public event Action<SpokenPart?>? Speaking;

#if WINDOWS
    private readonly Lazy<Platforms.Windows.Speech.WindowsVoice> _windows = new();
#endif

    public double? MouthNow =>
#if ANDROID
        _android.IsValueCreated ? _android.Value.MouthNow : null;
#elif WINDOWS
        _windows.IsValueCreated ? _windows.Value.MouthNow : null;
#else
        null;
#endif

    public void Prepare(SpeechTurnOptions? voice = null)
    {
#if ANDROID
        // Dựng bộ đọc và nạp giọng mất tới vài giây, làm trước ở luồng phụ
        _ = Task.Run(() => _android.Value.WarmAsync((float)(voice?.Rate ?? 1), (float)(voice?.Pitch ?? 1)));
#elif WINDOWS
        _ = Task.Run(() => _windows.Value.Wake());
#endif
    }

    public ISpeechTurn BeginTurn(SpeechTurnOptions options, CancellationToken ct = default) => new Turn(this, options, ct);

    /// <summary>Một lượt nhiều câu. Câu nào tới trước đọc trước, câu sau đã nằm sẵn trong hàng của bộ đọc nên nối liền.</summary>
    private sealed class Turn : ISpeechTurn
    {
        private readonly System.Threading.Channels.Channel<string> _line = System.Threading.Channels.Channel.CreateUnbounded<string>();

        public Turn(MauiTextToSpeechService voice, SpeechTurnOptions options, CancellationToken ct) => Finished = Task.Run(() => voice.RunTurnAsync(_line.Reader, options, ct), CancellationToken.None);

        public Task<bool> Finished { get; }

        public void Say(string sentence) => _line.Writer.TryWrite(sentence.Trim());

        public void End() => _line.Writer.TryComplete();
    }

    private async Task<bool> RunTurnAsync(System.Threading.Channels.ChannelReader<string> line, SpeechTurnOptions options, CancellationToken ct)
    {
        CancellationTokenSource mine;
        lock (_sync)
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            mine = _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        }

        bool spoke = false;
        IDisposable? quiet = null;
        try
        {
#if ANDROID
            var engine = _android.Value;
            if (await engine.ReadyAsync(mine.Token).ConfigureAwait(false) && engine.Use(options.Language, (float)options.Rate, (float)options.Pitch))
            {
                Task last = Task.CompletedTask;
                try
                {
                    await foreach (string sentence in line.ReadAllAsync(mine.Token).ConfigureAwait(false))
                    {
                        if (gate.IsListening) return spoke;
                        quiet ??= gate.Hold();
                        if (engine.Queue(sentence, flush: !spoke, () => Begin(sentence), (at, length) => Speaking?.Invoke(new SpokenPart(sentence, false, at, length))) is not { } done) break;
                        last = done;
                        spoke = true;
                    }

                    if (spoke) await engine.WaitAsync(last, mine.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    bool latest;
                    lock (_sync) latest = _activeCts is null || _activeCts == mine;
                    if (latest) engine.Stop();
                }

                return spoke;
            }
#elif WINDOWS
            if (_windows.Value.Use(options.Language, options.Rate, options.Pitch))
            {
                await foreach (string sentence in line.ReadAllAsync(mine.Token).ConfigureAwait(false))
                {
                    if (gate.IsListening) return spoke;
                    quiet ??= gate.Hold();
                    spoke |= await _windows.Value.QueueAsync(sentence, () => Begin(sentence), (at, length) => Speaking?.Invoke(new SpokenPart(sentence, false, at, length)), mine.Token).ConfigureAwait(false);
                }

                await _windows.Value.EmptyAsync(mine.Token).ConfigureAwait(false);
                return spoke;
            }
#endif
            // Máy không có giọng cho tiếng này thì cách chung cũng chỉ đọc bằng giọng sai: để chữ trên màn hình thay lời
            if (await ResolveLocaleAsync(options.Language).ConfigureAwait(false) is not { } locale || !CodeOf(locale).StartsWith(options.Language[..2], StringComparison.OrdinalIgnoreCase)) return false;
            await foreach (string sentence in line.ReadAllAsync(mine.Token).ConfigureAwait(false))
            {
                if (gate.IsListening) return spoke;
                quiet ??= gate.Hold();
                Speaking?.Invoke(new SpokenPart(sentence, false));
                spoke = true;
                await TextToSpeech.Default.SpeakAsync(sentence, new SpeechOptions { Pitch = (float)options.Pitch, Rate = (float)options.Rate, Volume = 1, Locale = locale }, mine.Token).ConfigureAwait(false);
            }
        }
        catch (OperationCanceledException)
        {
            // Bị ngắt lời
#if WINDOWS
            // Câu mới đã giành lượt thì chính nó dọn hàng, đừng xóa nhầm câu của nó
            lock (_sync) if (_activeCts is null || _activeCts == mine) _windows.Value.Silence();
#endif
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex); // bộ đọc hỏng: chữ vẫn còn trên màn hình
        }
        finally
        {
            quiet?.Dispose();
            bool last;
            lock (_sync) last = _activeCts is null || _activeCts == mine;
            if (last) Speaking?.Invoke(null);
        }

        return spoke;
    }

    /// <summary>Loa vừa bắt đầu câu này.</summary>
    private void Begin(string sentence)
    {
        BongTimes.Since("sound");
        Speaking?.Invoke(new SpokenPart(sentence, false));
    }

    public Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default) => SpeakAsync(text, languageCode, 1f, 1f, ct);

    public Task SpeakSlowlyAsync(string text, CancellationToken ct = default) => SpeakAsync(text, "en-US", 0.55f, 1f, ct);

    public Task SpeakAsAsync(string text, VinaFlash.Application.Characters.CastMember who, CancellationToken ct = default) =>
        SpeakAsync(text, "en-US", (float)who.Rate, (float)who.Pitch, ct);

    public Task SpeakAtAsync(string text, string languageCode, double rate, CancellationToken ct = default) => SpeakAsync(text, languageCode, (float)rate, 1f, ct);

    public async Task<IReadOnlyList<string>> EnglishVoicesAsync()
    {
        try
        {
            return (await TextToSpeech.Default.GetLocalesAsync().ConfigureAwait(false)).Select(CodeOf).Where(c => c.StartsWith("en-", StringComparison.OrdinalIgnoreCase)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // máy không có bộ đọc
            return [];
        }
    }

    /// <summary>Android tách ngôn ngữ và vùng, Windows và Apple gộp sẵn thành en-US.</summary>
    private static string CodeOf(Locale locale) => string.IsNullOrEmpty(locale.Country) || locale.Language.Contains('-') ? locale.Language : $"{locale.Language}-{locale.Country}";

    private async Task SpeakAsync(string text, string languageCode, float rate, float pitch, CancellationToken ct)
    {
        // Micro đang mở mà đọc câu mẫu thì máy nghe luôn giọng của chính nó
        if (string.IsNullOrWhiteSpace(text) || gate.IsListening)
        {
            return;
        }

        CancellationTokenSource linkedCts;
        lock (_sync)
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            linkedCts = _activeCts;
        }

        try
        {
            text = text.Trim();
            bool slow = rate < 0.7f;
            using var quiet = gate.Hold();
            Speaking?.Invoke(new SpokenPart(text, slow));
#if ANDROID
            if (await _android.Value.ReadyAsync(linkedCts.Token).ConfigureAwait(false)
                && await _android.Value.SpeakAsync(text, languageCode, rate, pitch, (at, length) => Speaking?.Invoke(new SpokenPart(text, slow, at, length)), linkedCts.Token).ConfigureAwait(false)) return;
#elif VF_APPLE
            if (await _apple.Value.SpeakAsync(text, languageCode, rate, pitch, (at, length) => Speaking?.Invoke(new SpokenPart(text, slow, at, length)), linkedCts.Token).ConfigureAwait(false)) return;
#elif WINDOWS
            // Tự phát ra loa: không cần bộ phát nhạc của Windows (bản N không có) và theo kịp khi đổi tai nghe
            if (await SpeakOnWindowsAsync(text, slow, languageCode, rate, pitch, linkedCts.Token).ConfigureAwait(false)) return;
            Platforms.Windows.Speech.MissingParts.Check("media");
#endif
            var locale = await ResolveLocaleAsync(languageCode).ConfigureAwait(false);
            var options = new SpeechOptions
            {
                Pitch = pitch,
                Volume = 1.0f,
                Rate = rate,
                Locale = locale
            };

            await TextToSpeech.Default.SpeakAsync(text, options, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Người dùng bấm phát âm từ khác hoặc chuyển thẻ -> bỏ qua bình thường
        }
        catch (Exception)
        {
            // Thiết bị / Emulator không có TTS engine -> không làm crash app
        }
        finally
        {
            // Câu khác đã chen vào thì câu đó mới là câu đang đọc
            bool last;
            lock (_sync) last = _activeCts is null || _activeCts == linkedCts;
            if (last) Speaking?.Invoke(null);
        }
    }

#if WINDOWS
    private async Task<bool> SpeakOnWindowsAsync(string text, bool slow, string language, float rate, float pitch, CancellationToken ct)
    {
        var speaker = _windows.Value;
        speaker.Silence();
        if (!speaker.Use(language, rate, pitch)) return false;
        try
        {
            if (!await speaker.QueueAsync(text, () => { }, (at, length) => Speaking?.Invoke(new SpokenPart(text, slow, at, length)), ct).ConfigureAwait(false)) return false;
            await speaker.EmptyAsync(ct).ConfigureAwait(false);
            return true;
        }
        catch (OperationCanceledException)
        {
            // Câu mới đã giành lượt thì chính nó dọn hàng, đừng xóa nhầm câu của nó
            lock (_sync) if (_activeCts is null || _activeCts.Token == ct) speaker.Silence();
            throw;
        }
        catch (Exception ex) when (ex is not TimeoutException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return false;
        }
    }
#endif

    public void Stop()
    {
        lock (_sync)
        {
            _activeCts?.Cancel();
            _activeCts?.Dispose();
            _activeCts = null;
        }
    }

    private async Task<Locale?> ResolveLocaleAsync(string languageCode)
    {
        if (_locales.TryGetValue(languageCode, out var known)) return known;

        var locales = await TextToSpeech.Default.GetLocalesAsync().ConfigureAwait(false);
        var localeList = locales?.ToList();
        if (localeList is null || localeList.Count == 0)
        {
            return null;
        }

        var langPrefix = languageCode.Split('-')[0];
        var found = localeList.FirstOrDefault(l => string.Equals(CodeOf(l), languageCode, StringComparison.OrdinalIgnoreCase))
            ?? localeList.FirstOrDefault(l => string.Equals(CodeOf(l).Split('-')[0], langPrefix, StringComparison.OrdinalIgnoreCase));
        if (found is not null) _locales[languageCode] = found;
        return found;
    }

    public void Dispose()
    {
        Stop();
    }
}
