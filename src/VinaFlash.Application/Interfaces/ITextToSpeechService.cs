namespace VinaFlash.Application.Interfaces;

/// <summary>
/// Trừu tượng hóa phát âm Text-to-Speech (TTS) để ViewModel không phụ thuộc trực tiếp vào API nền tảng.
/// </summary>
public interface ITextToSpeechService
{
    Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default);

    /// <summary>Đọc chậm từng tiếng. Máy không chỉnh được tốc độ thì đọc như thường.</summary>
    Task SpeakSlowlyAsync(string text, CancellationToken ct = default) => SpeakAsync(text, ct: ct);

    void Stop();
}
