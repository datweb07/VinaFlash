using VinaFlash.Application.Common;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Speaking;

/// <summary>
/// Cách nói với người học về kết quả nghe. Bộ nhận giọng trên Windows chỉ viết ra chữ chứ không đo phát âm,
/// nên ở đó chỉ nói "máy nghe thành", không khen hay chê phát âm.
/// </summary>
public static class HeardWords
{
    /// <summary>Bộ nghe chỉ viết ra chữ, không đo phát âm: bộ nghe chạy trong máy trên Windows.</summary>
    public static bool WordsOnly { get; } = OperatingSystem.IsWindows();

    /// <summary>Báo được lúc micro mở thật: chờ tới đó mới mời nói, không thì mất những chữ đầu.</summary>
    public static bool TellsWhenOpen => CanStop;

    /// <summary>
    /// Nút micro bấm lại được trong lúc đang nghe để dừng và lấy câu vừa nói. Lệnh của MVVM Toolkit mặc định tự khóa nút khi đang chạy.
    /// Máy Apple giữ cách chạy cũ vì chưa thử lại.
    /// </summary>
#if WINDOWS || ANDROID
    public const bool CanStop = true;
#else
    public const bool CanStop = false;
#endif

    /// <summary>Bấm dừng thì vẫn lấy câu vừa nói, thay vì bỏ cả lượt.</summary>
    public static bool StopKeepsWords => CanStop;

    /// <summary>Không qua chừng này lần thì mời gõ, không để ai kẹt bài vì máy nghe kém.</summary>
    public const int TriesBeforeTyping = 2;

    public static string Recognized(PronunciationAssessmentResult result, bool typed = false)
    {
        if (!WordsOnly || typed) return string.Format(AppStrings.BanDaNoiFormat, result.RecognizedText);
        string heard = string.Format(AppStrings.MayNgheThanhFormat, result.RecognizedText);
        var missing = result.Words.Where(w => w.Status == WordMatchStatus.Missing).Select(w => w.TargetWord).ToList();
        return missing.Count == 0 ? heard : heard + Environment.NewLine + string.Format(AppStrings.MayNgheThieuFormat, string.Join(", ", missing));
    }

    public static string Feedback(PronunciationAssessmentResult result, bool typed = false) =>
        !WordsOnly || typed ? result.FeedbackMessage
        : !result.IsPassed ? AppStrings.MayNgheChuaKhop
        : result.Words.All(w => w.Status == WordMatchStatus.Correct) ? AppStrings.MayNgheDuCau : AppStrings.MayNgheGanDu;

    /// <summary>Dòng dưới tiêu đề của tấm kết quả trong bài học.</summary>
    public static string InLesson(PronunciationAssessmentResult result, bool typed) =>
        !WordsOnly || typed ? $"{result.FeedbackMessage} ({result.OverallScorePercent:0.#}%)"
        : result.Words.All(w => w.Status == WordMatchStatus.Correct) ? AppStrings.MayNgheDuCau : Recognized(result);

    /// <summary>Micro không dùng được lúc này: mời gõ ngay chứ không bắt thử thêm.</summary>
    public static bool NeedsTyping(SpeechRecognitionResult result) =>
        result.ErrorCode is "FALLBACK_MANUAL_INPUT" or "SPEECH_SERVICE_UNAVAILABLE" || (WordsOnly && IsMicTrouble(result));

    public static bool IsMicTrouble(SpeechRecognitionResult result) => result.ErrorCode is "MICROPHONE_PERMISSION_DENIED" or "MIC_MISSING" or "MIC_BUSY" or "MIC_LOST" or "MIC_MUTED";

    public static string Why(SpeechRecognitionResult result, string fallback) => UserMessageMapper.For(null, result.ErrorMessage, fallback);

    /// <summary>Mở chỗ bật lại quyền micro.</summary>
    public static void OpenMicSettings()
    {
#if WINDOWS
        Safely.Run(Platforms.Windows.Speech.MicAccess.OpenSettingsAsync);
#else
        AppInfo.Current.ShowSettingsUI();
#endif
    }
}
