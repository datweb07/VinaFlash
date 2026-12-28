namespace VinaFlash.Application.Interfaces;

/// <summary>Chỗ máy đang đọc trong câu. <paramref name="Length"/> bằng 0 là vừa bắt đầu, chưa biết đang ở từ nào.</summary>
public sealed record SpokenPart(string Text, bool Slow, int Start = 0, int Length = 0);

/// <summary>
/// Trừu tượng hóa phát âm Text-to-Speech (TTS) để ViewModel không phụ thuộc trực tiếp vào API nền tảng.
/// </summary>
public interface ITextToSpeechService
{
    Task SpeakAsync(string text, string languageCode = "en-US", CancellationToken ct = default);

    /// <summary>Đọc chậm từng tiếng. Máy không chỉnh được tốc độ thì đọc như thường.</summary>
    Task SpeakSlowlyAsync(string text, CancellationToken ct = default) => SpeakAsync(text, ct: ct);

    /// <summary>Đọc bằng giọng của một bạn đồng hành. Máy không chỉnh được giọng thì đọc như thường.</summary>
    Task SpeakAsAsync(string text, Characters.CastMember who, CancellationToken ct = default) => SpeakAsync(text, ct: ct);

    /// <summary>Đọc bằng một giọng vùng khác, ví dụ en-GB, với tốc độ cho trước.</summary>
    Task SpeakAtAsync(string text, string languageCode, double rate, CancellationToken ct = default) => SpeakAsync(text, languageCode, ct);

    /// <summary>Các giọng tiếng Anh máy này có, ví dụ en-US, en-GB.</summary>
    Task<IReadOnlyList<string>> EnglishVoicesAsync() => Task.FromResult<IReadOnlyList<string>>([]);

    void Stop();

    /// <summary>Báo lúc bắt đầu đọc, mỗi khi sang từ mới (nếu máy cho biết), và null khi im. Có thể gọi từ luồng nền.</summary>
    event Action<SpokenPart?>? Speaking;
}
