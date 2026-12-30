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

    /// <summary>Mở một lượt nói nhiều câu: câu tới sau được đọc nối ngay sau câu trước.</summary>
    ISpeechTurn BeginTurn(SpeechTurnOptions options, CancellationToken ct = default) => new SentenceBySentence(this, options, ct);

    /// <summary>Miệng nên mở bao nhiêu ngay lúc này, 0 tới 1, tính từ chính tiếng đang phát. Null là máy không cho biết.</summary>
    double? MouthNow => null;

    /// <summary>Sắp cần đọc: đánh thức bộ đọc để câu đầu không phải chờ.</summary>
    /// <param name="voice">Giọng sắp dùng; null là giọng thường.</param>
    void Prepare(SpeechTurnOptions? voice = null)
    {
    }

    /// <summary>Báo lúc bắt đầu đọc, mỗi khi sang từ mới (nếu máy cho biết), và null khi im. Có thể gọi từ luồng nền.</summary>
    event Action<SpokenPart?>? Speaking;
}

/// <param name="Rate">1 là tốc độ thường.</param>
/// <param name="Pitch">1 là giọng thường, lớn hơn thì cao hơn.</param>
public sealed record SpeechTurnOptions(double Rate = 1, double Pitch = 1, string Language = "en-US");

/// <summary>Một lượt nói đang mở.</summary>
public interface ISpeechTurn
{
    /// <summary>Thêm một câu vào cuối hàng.</summary>
    void Say(string sentence);

    /// <summary>Không còn câu nào nữa.</summary>
    void End();

    /// <summary>Đã đọc hết hoặc đã bị dừng. Trả về false nếu máy không đọc được câu nào.</summary>
    Task<bool> Finished { get; }
}

/// <summary>Cách chung cho máy không có hàng đợi riêng: đọc xong câu này mới gọi câu sau.</summary>
internal sealed class SentenceBySentence : ISpeechTurn
{
    private readonly System.Threading.Channels.Channel<string> _line = System.Threading.Channels.Channel.CreateUnbounded<string>();

    public SentenceBySentence(ITextToSpeechService voice, SpeechTurnOptions options, CancellationToken ct) => Finished = RunAsync(voice, options, ct);

    public Task<bool> Finished { get; }

    public void Say(string sentence) => _line.Writer.TryWrite(sentence);

    public void End() => _line.Writer.TryComplete();

    private async Task<bool> RunAsync(ITextToSpeechService voice, SpeechTurnOptions options, CancellationToken ct)
    {
        bool spoke = false;
        try
        {
            await foreach (string sentence in _line.Reader.ReadAllAsync(ct).ConfigureAwait(false))
            {
                await voice.SpeakAtAsync(sentence, options.Language, options.Rate, ct).ConfigureAwait(false);
                spoke = true;
            }
        }
        catch (OperationCanceledException)
        {
            // Bị ngắt lời
        }

        return spoke;
    }
}
