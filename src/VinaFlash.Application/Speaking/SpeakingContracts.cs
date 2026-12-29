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
