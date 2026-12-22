using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Speaking;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.Services.Speaking;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>
/// Thẻ hiển thị điểm từng từ trong câu Speaking / Shadowing (tô màu Đúng / Gần đúng / Sai / Thiếu đạt WCAG AA).
/// </summary>
public sealed class WordScoreChipItem
{
    public string Word { get; init; } = string.Empty;
    public WordMatchStatus Status { get; init; }

    public Color ChipBackground => Status switch
    {
        WordMatchStatus.Correct => ThemeTokenHelper.GetColor("SuccessSoftLight", "SuccessSoftDark", Color.FromArgb("#D7FFB8")),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FFF3DB")),
        _ => ThemeTokenHelper.GetColor("ErrorSoftLight", "ErrorSoftDark", Color.FromArgb("#FFDFE0"))
    };

    public Color ChipBorder => Status switch
    {
        WordMatchStatus.Correct => ThemeTokenHelper.GetColor("SuccessLight", "SuccessDark", Color.FromArgb("#58CC02")),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.GetColor("WarningLight", "WarningDark", Color.FromArgb("#FF9600")),
        _ => ThemeTokenHelper.GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B"))
    };

    public Color ChipTextColor => Status switch
    {
        WordMatchStatus.Correct => ThemeTokenHelper.GetColor("PrimaryShadowLight", "PrimaryLight", Color.FromArgb("#3E8E00")),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
        _ => ThemeTokenHelper.GetColor("ErrorShadowLight", "ErrorLight", Color.FromArgb("#C81E1E"))
    };

    public static WordScoreChipItem FromScore(WordPronunciationScore score) => new()
    {
        Word = score.TargetWord,
        Status = score.Status
    };
}

public sealed record ShadowingPromptItem(
    string Topic,
    string TargetSentence,
    string Phonetic,
    string TranslationVi);

/// <summary>
/// Chế độ luyện nói "Shadowing": nghe câu mẫu TTS -> lặp lại vào micro -> chấm từng từ + nghe lại giọng mình.
/// </summary>
public sealed partial class ShadowingViewModel : BaseViewModel
{
    private static readonly IReadOnlyList<ShadowingPromptItem> BuiltInPrompts =
    [
        new("Chào hỏi", "Good morning, how are you doing today?", "/ɡʊd ˈmɔːr.nɪŋ haʊ ɑːr juː ˈduː.ɪŋ təˈdeɪ/", "Chào buổi sáng, hôm nay bạn thế nào?"),
        new("Làm quen", "Nice to meet you, my name is Minh.", "/naɪs tuː miːt juː maɪ neɪm ɪz mɪn/", "Rất vui được gặp bạn, tên tôi là Minh."),
        new("Quán cà phê", "Could I have a cup of iced coffee, please?", "/kʊd aɪ hæv ə kʌp əv aɪst ˈkɒf.i pliːz/", "Cho tôi một ly cà phê đá được không?"),
        new("Hỏi đường", "Excuse me, where is the nearest bus stop?", "/ɪkˈskjuːz miː weər ɪz ðə ˈnɪə.rɪst bʌs stɒp/", "Xin lỗi, trạm xe buýt gần nhất ở đâu vậy?"),
        new("Mua sắm", "How much does this jacket cost?", "/haʊ mʌtʃ dʌz ðɪs ˈdʒæk.ɪt kɒst/", "Chiếc áo khoác này giá bao nhiêu tiền?"),
        new("Công việc", "I will send you the report this afternoon.", "/aɪ wɪl send juː ðə rɪˈpɔːrt ðɪs ˌæf.tərˈnuːn/", "Tôi sẽ gửi báo cáo cho bạn vào chiều nay."),
        new("Đặt lịch", "Are you free for a quick meeting tomorrow?", "/ɑːr juː friː fɔːr ə kwɪk ˈmiː.tɪŋ təˈmɒr.əʊ/", "Ngày mai bạn có rảnh họp nhanh một chút không?"),
        new("Cảm ơn", "Thank you so much for your help today.", "/θæŋk juː səʊ mʌtʃ fɔːr jɔːr help təˈdeɪ/", "Cảm ơn bạn rất nhiều vì sự giúp đỡ hôm nay.")
    ];

    private readonly ITextToSpeechService _tts;
    private readonly ISpeechRecognizer _speechRecognizer;
    private readonly IPronunciationAssessor _assessor;
    private readonly ITempAudioPlaybackService _tempAudio;
    private readonly IReduceMotionService _reduceMotion;

    private int _currentIndex;
    private CancellationTokenSource? _countdownCts;

    public WaveformDrawable Waveform { get; } = new();
    public event Action? RequestWaveformInvalidate;

    [ObservableProperty]
    private string _progressText = "1 / 8";

    [ObservableProperty]
    private string _topicLabel = string.Empty;

    [ObservableProperty]
    private string _targetSentence = string.Empty;

    [ObservableProperty]
    private string _phonetic = string.Empty;

    [ObservableProperty]
    private string _translationVi = string.Empty;

    [ObservableProperty]
    private bool _isListening;

    [ObservableProperty]
    private string _countdownText = "Nhấn micro và lặp lại câu mẫu";

    [ObservableProperty]
    private bool _showManualFallback;

    [ObservableProperty]
    private string _manualTranscriptInput = string.Empty;

    [ObservableProperty]
    private bool _hasAssessment;

    [ObservableProperty]
    private string _scoreHeadline = string.Empty;

    [ObservableProperty]
    private string _feedbackMessage = string.Empty;

    [ObservableProperty]
    private string _recognizedText = string.Empty;

    [ObservableProperty]
    private bool _isRecordingSample;

    [ObservableProperty]
    private bool _hasTempRecording;

    [ObservableProperty]
    private bool _permissionDeniedPermanently;

    public string MicButtonText => IsListening ? "DỪNG NGHE" : "NHẤN ĐỂ LẶP LẠI";
    public string RecordSampleButtonText => IsRecordingSample ? "Dừng ghi âm nghe lại" : "Ghi âm để nghe lại giọng mình";

    public ObservableCollection<WordScoreChipItem> WordScores { get; } = new();

    public ShadowingViewModel(
        ITextToSpeechService tts,
        ISpeechRecognizer speechRecognizer,
        IPronunciationAssessor assessor,
        ITempAudioPlaybackService tempAudio,
        IReduceMotionService reduceMotion)
    {
        _tts = tts;
        _speechRecognizer = speechRecognizer;
        _assessor = assessor;
        _tempAudio = tempAudio;
        _reduceMotion = reduceMotion;
        Title = "Luyện nói Shadowing";
        ShowManualFallback = !speechRecognizer.IsNativeSpeechSupported;
        LoadCurrentPrompt();
    }

    partial void OnIsListeningChanged(bool value) => OnPropertyChanged(nameof(MicButtonText));
    partial void OnIsRecordingSampleChanged(bool value) => OnPropertyChanged(nameof(RecordSampleButtonText));

    private void LoadCurrentPrompt()
    {
        _tempAudio.ClearTempRecording();
        HasTempRecording = false;
        IsRecordingSample = false;
        HasAssessment = false;
        ErrorMessage = null;
        PermissionDeniedPermanently = false;
        WordScores.Clear();
        RecognizedText = string.Empty;
        ManualTranscriptInput = string.Empty;

        var item = BuiltInPrompts[_currentIndex];
        ProgressText = $"{_currentIndex + 1} / {BuiltInPrompts.Count}";
        TopicLabel = item.Topic.ToUpperInvariant();
        TargetSentence = item.TargetSentence;
        Phonetic = item.Phonetic;
        TranslationVi = item.TranslationVi;
        CountdownText = ShowManualFallback
            ? "Nghe giọng mẫu rồi nhập câu bạn đọc (chế độ Windows)"
            : "Bước 1: Nghe câu mẫu • Bước 2: Nhấn micro và lặp lại";

        Waveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
        Waveform.Reset();
        RequestWaveformInvalidate?.Invoke();
    }

    [RelayCommand]
    private async Task PlaySampleAsync()
    {
        if (string.IsNullOrWhiteSpace(TargetSentence)) return;
        try
        {
            await _tts.SpeakAsync(TargetSentence);
        }
        catch
        {
        }
    }

    [RelayCommand]
    private async Task ToggleListenAsync()
    {
        if (IsListening)
        {
            await _speechRecognizer.CancelAsync();
            StopCountdown();
            IsListening = false;
            return;
        }

        if (!_speechRecognizer.IsNativeSpeechSupported)
        {
            ShowManualFallback = true;
            await AssessManualInputAsync();
            return;
        }

        ErrorMessage = null;
        PermissionDeniedPermanently = false;
        IsListening = true;
        Waveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
        Waveform.IsListening = true;
        StartCountdown(12);

        try
        {
            var stt = await _speechRecognizer.RecognizeOnceAsync(
                locale: "en-US",
                timeoutSeconds: 12,
                onRmsLevelChanged: level =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        Waveform.Advance(level);
                        RequestWaveformInvalidate?.Invoke();
                    });
                });

            if (!stt.IsSuccess)
            {
                ErrorMessage = stt.ErrorMessage;
                PermissionDeniedPermanently = stt.PermissionDeniedPermanently;
                if (stt.ErrorCode is "FALLBACK_MANUAL_INPUT" or "SPEECH_SERVICE_UNAVAILABLE")
                {
                    ShowManualFallback = true;
                }
                return;
            }

            await EvaluateTranscriptAsync(stt.Transcript);
        }
        finally
        {
            StopCountdown();
            IsListening = false;
            Waveform.Reset();
            RequestWaveformInvalidate?.Invoke();
        }
    }

    [RelayCommand]
    private async Task AssessManualInputAsync()
    {
        if (string.IsNullOrWhiteSpace(ManualTranscriptInput))
        {
            ErrorMessage = "Hãy nhập câu tiếng Anh bạn vừa đọc để chấm phát âm.";
            return;
        }

        ErrorMessage = null;
        await EvaluateTranscriptAsync(ManualTranscriptInput);
    }

    [RelayCommand]
    private async Task ToggleRecordSampleAsync()
    {
        if (IsRecordingSample)
        {
            HasTempRecording = await _tempAudio.StopTempRecordingAsync();
            IsRecordingSample = false;
            return;
        }

        bool started = await _tempAudio.StartTempRecordingAsync();
        IsRecordingSample = started;
        if (!started)
        {
            ErrorMessage = "Không thể khởi động ghi âm tạm thời. Hãy kiểm tra quyền Micro.";
        }
    }

    [RelayCommand]
    private async Task PlayOwnRecordingAsync()
    {
        await _tempAudio.PlayTempRecordingAsync();
    }

    [RelayCommand]
    private void OpenAppSettings()
    {
        AppInfo.Current.ShowSettingsUI();
    }

    [RelayCommand]
    private void NextPrompt()
    {
        _currentIndex = (_currentIndex + 1) % BuiltInPrompts.Count;
        LoadCurrentPrompt();
    }

    [RelayCommand]
    private void PreviousPrompt()
    {
        _currentIndex = (_currentIndex - 1 + BuiltInPrompts.Count) % BuiltInPrompts.Count;
        LoadCurrentPrompt();
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        Cleanup();
        await Shell.Current.GoToAsync("..");
    }

    public void Cleanup()
    {
        StopCountdown();
        _ = _speechRecognizer.CancelAsync();
        _tempAudio.ClearTempRecording();
        HasTempRecording = false;
    }

    private async Task EvaluateTranscriptAsync(string transcript)
    {
        var result = await _assessor.AssessAsync(TargetSentence, transcript, passThreshold: 70.0);
        RecognizedText = $"Bạn đã nói: \"{result.RecognizedText}\"";
        ScoreHeadline = $"Độ khớp: {result.OverallScorePercent:0.#}% • {(result.IsPassed ? "Đạt!" : "Thử lại nhé")}";
        FeedbackMessage = result.FeedbackMessage;
        HasAssessment = true;

        WordScores.Clear();
        foreach (var w in result.Words)
        {
            WordScores.Add(WordScoreChipItem.FromScore(w));
        }
    }

    private void StartCountdown(int seconds)
    {
        StopCountdown();
        _countdownCts = new CancellationTokenSource();
        var token = _countdownCts.Token;

        _ = Task.Run(async () =>
        {
            for (int remaining = seconds; remaining >= 0 && !token.IsCancellationRequested; remaining--)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    CountdownText = $"Đang nghe... còn {remaining} giây";
                    Waveform.Advance(0.28);
                    RequestWaveformInvalidate?.Invoke();
                });

                try
                {
                    await Task.Delay(1000, token);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }
        }, token);
    }

    private void StopCountdown()
    {
        try
        {
            _countdownCts?.Cancel();
            _countdownCts?.Dispose();
            _countdownCts = null;
        }
        catch
        {
        }
    }
}
