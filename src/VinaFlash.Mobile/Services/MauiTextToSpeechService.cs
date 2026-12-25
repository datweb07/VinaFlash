using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;

namespace VinaFlash.Mobile.Services;

public sealed class MauiTextToSpeechService(SoundGate gate) : ITextToSpeechService, IDisposable
{
    private readonly object _sync = new();
    private CancellationTokenSource? _activeCts;
    private Locale? _cachedEnglishLocale;

    public Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default) => SpeakAsync(text, languageCode, 1f, ct);

    public Task SpeakSlowlyAsync(string text, CancellationToken ct = default) => SpeakAsync(text, "en-US", 0.55f, ct);

    private async Task SpeakAsync(string text, string languageCode, float rate, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(text))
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
            var locale = await ResolveLocaleAsync(languageCode).ConfigureAwait(false);
            var options = new SpeechOptions
            {
                Pitch = 1.0f,
                Volume = 1.0f,
                Rate = rate,
                Locale = locale
            };

            using var quiet = gate.Hold();
            await TextToSpeech.Default.SpeakAsync(text.Trim(), options, linkedCts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // Người dùng bấm phát âm từ khác hoặc chuyển thẻ -> bỏ qua bình thường
        }
        catch (Exception)
        {
            // Thiết bị / Emulator không có TTS engine -> không làm crash app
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
        if (_cachedEnglishLocale is not null)
        {
            return _cachedEnglishLocale;
        }

        var locales = await TextToSpeech.Default.GetLocalesAsync().ConfigureAwait(false);
        var localeList = locales?.ToList();
        if (localeList is null || localeList.Count == 0)
        {
            return null;
        }

        var langPrefix = languageCode.Split('-')[0];
        _cachedEnglishLocale =
            localeList.FirstOrDefault(l =>
                string.Equals($"{l.Language}-{l.Country}", languageCode, StringComparison.OrdinalIgnoreCase))
            ?? localeList.FirstOrDefault(l =>
                string.Equals(l.Language, langPrefix, StringComparison.OrdinalIgnoreCase));

        return _cachedEnglishLocale;
    }

    public void Dispose()
    {
        Stop();
    }
}
