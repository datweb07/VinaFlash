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
