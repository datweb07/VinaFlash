using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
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
        WordMatchStatus.Correct => ThemeTokenHelper.Themed("SuccessSoft"),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.Themed("WarningSoft"),
        _ => ThemeTokenHelper.Themed("ErrorSoft")
    };

    public Color ChipBorder => Status switch
    {
        WordMatchStatus.Correct => ThemeTokenHelper.Themed("Success"),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.Themed("Warning"),
        _ => ThemeTokenHelper.Themed("Error")
    };

    public Color ChipTextColor => Status switch
    {
        WordMatchStatus.Correct => ThemeTokenHelper.Get(ThemeTokenHelper.IsDark ? "PrimaryLight" : "PrimaryShadowLight"),
        WordMatchStatus.AlmostCorrect => ThemeTokenHelper.Themed("WarningText"),
        _ => ThemeTokenHelper.Get(ThemeTokenHelper.IsDark ? "ErrorLight" : "ErrorShadowLight")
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
        new(AppStrings.ChaoHoi, "Good morning, how are you doing today?", AppStrings.DMRNHaR, AppStrings.ChaoBuoiSangHomNayBan),
        new(AppStrings.LamQuen, "Nice to meet you, my name is Minh.", AppStrings.NaSTuMiTJu, AppStrings.RatVuiDuocGapBanTen),
        new(AppStrings.QuanCaPhe, "Could I have a cup of iced coffee, please?", AppStrings.KDAHVK, AppStrings.ChoToiMotLyCaPhe),
        new(AppStrings.HoiDuong, "Excuse me, where is the nearest bus stop?", AppStrings.KSkjuZMiWeR, AppStrings.XinLoiTramXeBuytGan),
        new(AppStrings.MuaSam, "How much does this jacket cost?", AppStrings.HaMTDZS, AppStrings.ChiecAoKhoacNayGiaBao),
        new(AppStrings.ReasonWork, "I will send you the report this afternoon.", AppStrings.AWLSendJuR, AppStrings.ToiSeGuiBaoCaoCho),
        new(AppStrings.DatLich, "Are you free for a quick meeting tomorrow?", AppStrings.RJuFriFRKw, AppStrings.NgayMaiBanCoRanhHop),
        new(AppStrings.CamOn, "Thank you so much for your help today.", AppStrings.KJuSMTF, AppStrings.CamOnBanRatNhieuVi)
    ];

    private readonly ITextToSpeechService _tts;
    private readonly ISpeechRecognizer _speechRecognizer;
    private readonly IPronunciationAssessor _assessor;
    private readonly ITempAudioPlaybackService _tempAudio;
    private readonly IReduceMotionService _reduceMotion;

    private int _currentIndex, _misses;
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
    private string _countdownText = AppStrings.NhanMicroVaLapLaiCau;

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

    /// <summary>Máy không thu âm được thì đừng mời bấm một nút chỉ để báo là không làm được.</summary>
    public bool CanRecord => _speechRecognizer.IsNativeSpeechSupported;

    public string TypeInsteadText => CanRecord && HeardWords.WordsOnly ? AppStrings.MayNgheChuaRaThiGo : AppStrings.MayNayChuaHoTroGhi;

    public string MicButtonText => IsListening ? AppStrings.DungNghe : AppStrings.NhanDeLapLai;
    public string RecordSampleButtonText => IsRecordingSample ? AppStrings.DungGhiAmNgheLai : AppStrings.GhiAmDeNgheLaiGiong;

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
        Title = AppStrings.PracticeSpeak;
        ShowManualFallback = !speechRecognizer.IsNativeSpeechSupported;
        LoadCurrentPrompt();
        _speechRecognizer.Prepare();
        if (OperatingSystem.IsAndroid()) _tts.Prepare();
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
        _misses = 0;
        ShowManualFallback = !CanRecord;

        var item = BuiltInPrompts[_currentIndex];
        ProgressText = $"{_currentIndex + 1} / {BuiltInPrompts.Count}";
        TopicLabel = item.Topic;
        TargetSentence = item.TargetSentence;
        Phonetic = item.Phonetic;
        TranslationVi = item.TranslationVi;
        CountdownText = ShowManualFallback
            ? AppStrings.NgheGiongMauRoiNhapCau
            : AppStrings.Buoc1NgheCauMauBuoc;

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

    [RelayCommand(AllowConcurrentExecutions = HeardWords.CanStop)]
    private async Task ToggleListenAsync()
    {
        if (IsListening)
        {
            if (HeardWords.StopKeepsWords)
            {
                // Lượt nghe đang chạy tự chấm phần đã nghe rồi tự dọn
                await _speechRecognizer.StopAsync();
                return;
            }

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
        bool open = !HeardWords.TellsWhenOpen;
        if (open) StartCountdown(12);
        else CountdownText = AppStrings.DangMoMicro;

        try
        {
            var stt = await _speechRecognizer.ReadAloudAsync(
                TargetSentence,
                12,
                level =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        if (!IsListening) return;
                        if (!open)
                        {
                            // Micro mở thật rồi mới đếm giờ và mời nói
                            open = true;
                            StartCountdown(12);
                        }

                        Waveform.Advance(level);
                        RequestWaveformInvalidate?.Invoke();
                    });
                });

            if (!stt.IsSuccess)
            {
                ErrorMessage = HeardWords.Why(stt, AppStrings.ChuaNgheRoBanThuLai);
                PermissionDeniedPermanently = stt.PermissionDeniedPermanently;
                if (HeardWords.NeedsTyping(stt) || Missed(stt.ErrorCode != "CANCELLED"))
                {
                    ShowManualFallback = true;
                }
                return;
            }

            if (!await EvaluateTranscriptAsync(stt.Transcript) && Missed(true)) ShowManualFallback = true;
        }
        finally
        {
            StopCountdown();
            IsListening = false;
            CountdownText = ShowManualFallback ? AppStrings.NgheGiongMauRoiNhapCau : AppStrings.Buoc1NgheCauMauBuoc;
            Waveform.Reset();
            RequestWaveformInvalidate?.Invoke();
        }
    }

    [RelayCommand]
    private async Task AssessManualInputAsync()
    {
        if (string.IsNullOrWhiteSpace(ManualTranscriptInput))
        {
            ErrorMessage = AppStrings.HayNhapCauTiengAnhBan;
            return;
        }

        ErrorMessage = null;
        await EvaluateTranscriptAsync(ManualTranscriptInput, typed: true);
    }

    /// <summary>Đếm lượt không qua; đủ số lượt thì mời gõ. Chỉ Windows, nơi máy hay nghe nhầm hơn.</summary>
    private bool Missed(bool counts) => HeardWords.WordsOnly && counts && ++_misses >= HeardWords.TriesBeforeTyping;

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
            ErrorMessage = _tempAudio.Problem ?? AppStrings.KhongTheKhoiDongGhiAm;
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
        HeardWords.OpenMicSettings();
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
        await AppShell.Main.GoToAsync("..");
    }

    public void Cleanup()
    {
        StopCountdown();
        _ = _speechRecognizer.CancelAsync();
        _tempAudio.ClearTempRecording();
        HasTempRecording = false;
    }

    private async Task<bool> EvaluateTranscriptAsync(string transcript, bool typed = false)
    {
        var result = await _assessor.AssessAsync(TargetSentence, transcript, passThreshold: 70.0);
        RecognizedText = HeardWords.Recognized(result, typed);
        ScoreHeadline = string.Format(AppStrings.DoKhopFormat, result.OverallScorePercent, ((result.IsPassed ? AppStrings.Dat : AppStrings.ThuLaiNhe)));
        FeedbackMessage = HeardWords.Feedback(result, typed);
        HasAssessment = true;

        WordScores.Clear();
        foreach (var w in result.Words)
        {
            WordScores.Add(WordScoreChipItem.FromScore(w));
        }

        return result.IsPassed;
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
                    if (token.IsCancellationRequested) return;
                    CountdownText = string.Format(AppStrings.DangNgheConGiayFormat, remaining);
                    if (HeardWords.WordsOnly) return; // sóng âm chỉ chạy theo giọng thật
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
