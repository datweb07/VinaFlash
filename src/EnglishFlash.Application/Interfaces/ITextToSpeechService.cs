namespace EnglishFlash.Application.Interfaces;

/// <summary>
/// Trừu tượng hóa phát âm Text-to-Speech (TTS) để ViewModel không phụ thuộc trực tiếp vào API nền tảng.
/// </summary>
public interface ITextToSpeechService
{
    Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default);
    void Stop();
}
