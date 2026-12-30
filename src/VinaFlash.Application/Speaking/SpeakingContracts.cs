using System.Text.Json;

namespace VinaFlash.Application.Speaking;

public enum WordMatchStatus
{
    Correct = 0,
    AlmostCorrect = 1,
    Incorrect = 2,
    Missing = 3
}

public sealed record WordPronunciationScore(
    string TargetWord,
    string? SpokenWord,
    WordMatchStatus Status,
    double SimilarityPercent);

public sealed record PronunciationAssessmentResult(
    double OverallScorePercent,
    bool IsPassed,
    string RecognizedText,
    string TargetSentence,
    IReadOnlyList<WordPronunciationScore> Words,
    string FeedbackMessage,
    string ProviderName);

public sealed record SpeechRecognitionResult(
    bool IsSuccess,
    string Transcript,
    string? ErrorCode = null,
    string? ErrorMessage = null,
    bool PermissionDeniedPermanently = false,
    IReadOnlyList<string>? Alternatives = null);

/// <summary>
/// Feature flag & hạn mức cho tính năng Luyện nói (đọc từ AppSetting key "speakingSettings").
/// Mặc định TẮT cloud pronunciation để không phát sinh chi phí ngoài ý muốn; không lưu ghi âm mặc định.
/// </summary>
public sealed record SpeakingFeatureSettings
{
    public const string AppSettingKey = "speakingSettings";

    public bool CloudPronunciationEnabled { get; init; } = false;
    public int CloudDailyLimitPerUser { get; init; } = 20;
    public int MaxSkipSpeakingPerLesson { get; init; } = 2;
    public int AudioRetentionDays { get; init; } = 0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static SpeakingFeatureSettings Default { get; } = new();

    public static SpeakingFeatureSettings FromJsonOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Default;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<SpeakingFeatureSettings>(json, JsonOptions);
            if (parsed is null)
            {
                return Default;
            }

            return parsed with
            {
                CloudDailyLimitPerUser = Math.Clamp(parsed.CloudDailyLimitPerUser, 0, 500),
                MaxSkipSpeakingPerLesson = Math.Clamp(parsed.MaxSkipSpeakingPerLesson, 0, 10),
                AudioRetentionDays = Math.Clamp(parsed.AudioRetentionDays, 0, 30)
            };
        }
        catch (JsonException)
        {
            return Default;
        }
    }
}

/// <summary>
/// Interface trừu tượng cho bộ nhận dạng giọng nói (STT) ở tầng Application.
/// Cho phép hoán đổi giữa bộ nhận giọng của Android, của Apple và Vosk trên Windows.
/// </summary>
/// <param name="UntilPause">Im một nhịp là xong (rảnh tay). False thì chờ người học bấm Gửi.</param>
/// <param name="OnOpen">Micro đã thật sự mở.</param>
/// <param name="OnText">Toàn bộ chữ đã nghe tới lúc này.</param>
/// <param name="OnRest">Im quá lâu nên micro đã đóng, chữ vẫn giữ và đang chờ bấm Gửi.</param>
/// <param name="ExpectedWords">Đang đọc một câu dài chừng này chữ: ngừng ở dấu phẩy, mới đọc được một phần thì nghe tiếp. 0 là không biết trước.</param>
public sealed record Dictation(
    string Locale,
    TimeSpan Limit,
    bool UntilPause = false,
    Action? OnOpen = null,
    Action<string>? OnText = null,
    Action<double>? OnLevel = null,
    Action? OnRest = null,
    int ExpectedWords = 0)
{
    /// <summary>Đọc chưa tới bảy phần mười câu.</summary>
    public bool StillShort(string heard) =>
        ExpectedWords > 0 && heard.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length < ExpectedWords * 0.7;
}

/// <summary>Ghép những đoạn nghe rời nhau thành một câu.</summary>
public sealed class HeardSoFar
{
    private readonly object _sync = new();
    private string _kept = string.Empty, _now = string.Empty;

    public string Text
    {
        get { lock (_sync) return Join(_kept, _now); }
    }

    /// <summary>Đoạn đang nghe dở; đoạn sau thay đoạn trước. Bộ nghe đôi khi báo rỗng giữa chừng, khi đó giữ chữ cũ.</summary>
    public void Hear(string? partial)
    {
        if (string.IsNullOrWhiteSpace(partial)) return;
        lock (_sync) _now = partial.Trim();
    }

    /// <summary>Đoạn này đã xong. Kết quả cuối rỗng thì giữ những chữ đã hiện.</summary>
    public void Keep(string? final = null)
    {
        lock (_sync)
        {
            _kept = Join(_kept, string.IsNullOrWhiteSpace(final) ? _now : final.Trim());
            _now = string.Empty;
        }
    }

    private static string Join(string a, string b) => a.Length == 0 ? b : b.Length == 0 ? a : $"{a} {b}";
}

public interface ISpeechRecognizer
{
    bool IsNativeSpeechSupported { get; }

    /// <param name="choices">
    /// Chỉ cho máy chọn trong các câu này hoặc "từ khác". Dùng khi phân biệt nhóm từ gần giống; bài luyện nói thì để trống,
    /// vì máy biết trước đáp án sẽ khen cả người đọc sai. Nền tảng nào không làm được thì bỏ qua.
    /// </param>
    Task<SpeechRecognitionResult> RecognizeOnceAsync(
        string locale = "en-US",
        int timeoutSeconds = 12,
        Action<double>? onRmsLevelChanged = null,
        CancellationToken ct = default,
        IReadOnlyList<string>? choices = null);

    /// <summary>
    /// Nghe để viết ra chữ khi trò chuyện: chữ hiện dần, ngừng giữa câu không mất phần trước.
    /// <see cref="StopAsync"/> kết thúc và lấy hết những gì đã nghe.
    /// </summary>
    Task<SpeechRecognitionResult> DictateAsync(Dictation how, CancellationToken ct = default) =>
        RecognizeOnceAsync(how.Locale, (int)how.Limit.TotalSeconds, how.OnLevel, ct);

    /// <summary>Nghe người học đọc to một câu cho sẵn. Câu này chỉ để biết đọc xong chưa, không gợi ý cho máy nghe.</summary>
    Task<SpeechRecognitionResult> ReadAloudAsync(string sentence, int timeoutSeconds, Action<double>? onLevel = null, CancellationToken ct = default) =>
        RecognizeOnceAsync("en-US", timeoutSeconds, onLevel, ct);

    /// <summary>Máy nghe được cả tiếng Việt.</summary>
    bool HearsVietnamese => false;

    /// <summary>Bỏ lượt nghe: rời trang, gác máy.</summary>
    Task CancelAsync();

    /// <summary>Người học bấm dừng vì đã nói xong: chấm phần đã nghe được. Nền tảng nào không tách được thì bỏ lượt nghe.</summary>
    Task StopAsync() => CancelAsync();

    /// <summary>Người học vừa vào chỗ luyện nói: nạp sẵn những gì cần để lượt đầu không phải chờ.</summary>
    void Prepare()
    {
    }
}

/// <summary>
/// Interface trừu tượng cho bộ chấm điểm phát âm ở tầng Application.
/// Mặc định dùng <see cref="LocalPronunciationAssessor"/> (miễn phí, chạy offline);
/// có thể thay bằng Azure/Google Cloud Pronunciation Assessment khi bật feature flag.
/// </summary>
public interface IPronunciationAssessor
{
    string ProviderName { get; }

    Task<PronunciationAssessmentResult> AssessAsync(
        string targetSentence,
        string recognizedTranscript,
        IReadOnlyList<string>? acceptedVariants = null,
        double passThreshold = 70.0,
        ReadOnlyMemory<byte> audioBytes = default,
        CancellationToken ct = default);
}
