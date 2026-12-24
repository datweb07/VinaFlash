using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Speaking;
using VinaFlash.Mobile.Services.Rewards;
using VinaFlash.Mobile.Services.Speaking;

namespace VinaFlash.Mobile.ViewModels;

public sealed partial class ChoiceOptionItem : ObservableObject
{
    public int Index { get; init; }
    public string Badge { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;

    [ObservableProperty]
    private AnswerOptionState _state = AnswerOptionState.Default;
}

public sealed partial class WordTokenItem : ObservableObject
{
    public int Id { get; init; }
    public string Word { get; init; } = string.Empty;

    [ObservableProperty]
    private bool _isSelected;

    public ComponentTone Tone => IsSelected ? ComponentTone.Accent : ComponentTone.Neutral;

    public bool BankShadowVisible => !IsSelected;

    public Color BankBackground => IsSelected
        ? ThemeTokenHelper.Themed("Border")
        : ThemeTokenHelper.Themed("Canvas");

    public Color BankBorder => ThemeTokenHelper.Themed("Border");

    public Color BankTextColor => IsSelected
        ? Colors.Transparent
        : ThemeTokenHelper.Themed("TextPrimary");

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(Tone));
        OnPropertyChanged(nameof(BankShadowVisible));
        OnPropertyChanged(nameof(BankBackground));
        OnPropertyChanged(nameof(BankTextColor));
    }
}

public sealed partial class MatchPairNode : ObservableObject
{
    public string Key { get; init; } = string.Empty;
    public string Text { get; init; } = string.Empty;
    public bool IsLeft { get; init; }

    [ObservableProperty]
    private AnswerOptionState _state = AnswerOptionState.Default;
}

[QueryProperty(nameof(LessonIdString), "lessonId")]
public sealed partial class LessonPlayerViewModel : BaseViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly IAnswerGradingService _gradingService;
    private readonly ITextToSpeechService _tts;
    private readonly IApiClient _apiClient;
    private readonly Services.IAppPreferencesService _appPreferences;
    private readonly Services.IAutoSyncCoordinator _autoSync;
    private readonly Services.IVfDialogService _dialogService;
    private readonly IHomeSnapshotService? _home = IPlatformApplication.Current?.Services.GetService<IHomeSnapshotService>();

    private readonly Queue<ResultStep> _followUps = new();
    private Task<IReadOnlyList<VinaFlash.Application.Quests.QuestProgressDto>?>? _questsBefore;

    [ObservableProperty]
    private ResultStep? _resultStep;

    [ObservableProperty]
    private bool _isPreparingResult;

    public bool HasResultStep => ResultStep is not null;

    partial void OnResultStepChanged(ResultStep? value) => OnPropertyChanged(nameof(HasResultStep));

    /// <summary>Mỗi màn một nút: hết hàng đợi thì về lộ trình.</summary>
    [RelayCommand]
    private async Task ContinueResultAsync()
    {
        if (_followUps.TryDequeue(out var next)) ResultStep = next;
        else await ExitLessonCommand.ExecuteAsync(null);
    }

    private async Task<IReadOnlyList<VinaFlash.Application.Quests.QuestProgressDto>?> ReadQuestsAsync()
    {
        var result = await _apiClient.GetQuestsAsync();
        return result.IsSuccess ? result.Value : null;
    }

    /// <summary>Chuỗi ngày (bài đầu trong ngày) → nhiệm vụ vừa tiến triển → vật phẩm sự kiện.</summary>
    private async Task PrepareFollowUpsAsync(bool firstOfDay, int streak, int todayXp, int goalXp)
    {
        if (firstOfDay && streak > 0)
        {
            _followUps.Enqueue(new ResultStep("flame.png", string.Format(AppStrings.ChuoiNgayFormat, streak), AppStrings.MaiHocTiepDeGiuLua));
        }

        var before = _questsBefore is null ? null : await _questsBefore;
        var after = before is null ? null : await ReadQuestsAsync();
        var moved = after?
            .Where(q => q.CurrentValue > (before!.FirstOrDefault(b => b.QuestId == q.QuestId)?.CurrentValue ?? 0))
            .Take(3).ToList();
        if (moved is { Count: > 0 })
        {
            _followUps.Enqueue(new ResultStep("chest_ready.png", AppStrings.NhiemVuTienThem,
                string.Join("\n", moved.Select(q => $"{q.Title}: {Math.Min(q.CurrentValue, q.TargetValue)}/{q.TargetValue}"))));
        }
        else if (goalXp > 0 && todayXp > 0)
        {
            _followUps.Enqueue(new ResultStep("chest_ready.png", AppStrings.MucTieuHomNay, $"{Math.Min(todayXp, goalXp)}/{goalXp} XP"));
        }

        if (_home is null) return;
        var eventsBefore = (await _home.GetCachedAsync())?.ActiveEvents;
        var eventsAfter = (await _home.RefreshAsync(force: true))?.ActiveEvents;
        foreach (var item in eventsAfter ?? [])
        {
            var old = eventsBefore?.FirstOrDefault(e => e.EventId == item.EventId);
            int earned = old is null ? 0 : item.EarnedCurrencyTotal - old.EarnedCurrencyTotal;
            if (earned <= 0) continue;
            _followUps.Enqueue(new ResultStep("chest_open.png", item.Name, $"+{earned} {item.CurrencyName}"));
            break;
        }
    }
    private readonly IRewardQueue _rewardQueue;
    private readonly ISpeechRecognizer _speechRecognizer;
    private readonly IPronunciationAssessor _pronunciationAssessor;
    private readonly ITempAudioPlaybackService _tempAudio;
    private readonly IReduceMotionService _reduceMotion;
    private readonly Stopwatch _stopwatch = new();

    public WaveformDrawable SpeakingWaveform { get; } = new();
    public event Action? RequestSpeakingWaveformInvalidate;

    private LessonDetailDto? _lesson;
    private int _currentIndex;
    private int _correctCount;
    private int _wrongCount;
    private int _spokenCount;
    private int _speakingSkipsUsed;
    private CancellationTokenSource? _speakingCountdownCts;

    // Parsed payload state for current exercise
    private MultipleChoicePayload? _mcPayload;
    private TranslatePayload? _translatePayload;
    private WordOrderPayload? _wordOrderPayload;
    private FillBlankPayload? _fillBlankPayload;
    private ListenAndTypePayload? _listenTypePayload;
    private ListenChoosePayload? _listenChoosePayload;
    private MatchPairsPayload? _matchPairsPayload;
    private SpeakingPayload? _speakingPayload;
    private PronunciationAssessmentResult? _lastSpeakingResult;

    private MatchPairNode? _selectedLeftMatch;
    private readonly Dictionary<string, string> _matchedPairs = new();

    [ObservableProperty]
    private string _lessonIdString = string.Empty;

    [ObservableProperty]
    private string _lessonTitle = string.Empty;

    [ObservableProperty]
    private double _progressRatio;

    [ObservableProperty]
    private string _progressText = "0 / 0";

    [ObservableProperty]
    private string _exerciseTypeLabel = string.Empty;

    [ObservableProperty]
    private string _prompt = string.Empty;

    [ObservableProperty]
    private string _sourceText = string.Empty;

    [ObservableProperty]
    private string _hintText = string.Empty;

    [ObservableProperty]
    private string _audioTtsText = string.Empty;

    [ObservableProperty]
    private bool _hasAudio;

    // Exercise mode visibility flags
    [ObservableProperty]
    private bool _isChoiceMode;

    [ObservableProperty]
    private bool _isTextInputMode;

    [ObservableProperty]
    private bool _isWordOrderMode;

    [ObservableProperty]
    private bool _isMatchPairsMode;

    [ObservableProperty]
    private bool _isSpeakingMode;

    [ObservableProperty]
    private string _speakingTargetSentence = string.Empty;

    [ObservableProperty]
    private string _speakingPhonetic = string.Empty;

    [ObservableProperty]
    private string _speakingTranslationVi = string.Empty;

    [ObservableProperty]
    private bool _isSpeakingListening;

    [ObservableProperty]
    private string _speakingCountdownText = string.Empty;

    [ObservableProperty]
    private string _speakingRecognizedText = string.Empty;

    [ObservableProperty]
    private string _speakingScoreLabel = string.Empty;

    [ObservableProperty]
    private bool _showSpeakingManualFallback;

    [ObservableProperty]
    private string _speakingManualInput = string.Empty;

    [ObservableProperty]
    private bool _speakingPermissionDeniedPermanently;

    [ObservableProperty]
    private bool _isRecordingSpeakingSample;

    [ObservableProperty]
    private bool _hasSpeakingTempRecording;

    public string SpeakingMicButtonText => IsSpeakingListening ? AppStrings.DungNghe : AppStrings.NhanDeNoi;
    public string SpeakingRecordButtonText => IsRecordingSpeakingSample ? AppStrings.DungGhiAm : AppStrings.GhiAmDeNgheLai;
    public bool CanSkipSpeaking => _speakingSkipsUsed < SpeakingFeatureSettings.Default.MaxSkipSpeakingPerLesson;
    public string SkipSpeakingButtonText => string.Format(AppStrings.KhongNoiDuocLucNayConFormat, Math.Max(0, SpeakingFeatureSettings.Default.MaxSkipSpeakingPerLesson - _speakingSkipsUsed));

    public ObservableCollection<WordScoreChipItem> SpeakingWordScores { get; } = new();

    [ObservableProperty]
    private string _userTextAnswer = string.Empty;

    [ObservableProperty]
    private string _selectedSentencePreview = string.Empty;

    [ObservableProperty]
    private bool _hasNoSelectedWords = true;

    [ObservableProperty]
    private bool _hasSelectedWords;

    // Feedback state
    [ObservableProperty]
    private bool _isChecked;

    [ObservableProperty]
    private string _feedbackTitle = string.Empty;

    [ObservableProperty]
    private string _feedbackMessage = string.Empty;

    [ObservableProperty]
    private string _explanationText = string.Empty;

    [ObservableProperty]
    private ComponentTone _feedbackTone = ComponentTone.Success;

    // Completion / Summary state
    [ObservableProperty]
    private bool _isCompleted;

    [ObservableProperty]
    private int _earnedXp;

    [ObservableProperty]
    private double _accuracyPercent;

    [ObservableProperty]
    private string _durationText = "00:00";

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private string _summarySyncStatus = string.Empty;

    [ObservableProperty]
    private string _vocabularyAddedMessage = string.Empty;

    [ObservableProperty]
    private bool _hasVocabulary;

    // Feature flag hệ thống tim (MẶC ĐỊNH TẮT)
    [ObservableProperty]
    private bool _isHeartsEnabled;

    [ObservableProperty]
    private int _heartsRemaining = 5;

    public ObservableCollection<ChoiceOptionItem> ChoiceItems { get; } = new();
    public ObservableCollection<string> QuickFillChoices { get; } = new();
    public ObservableCollection<WordTokenItem> WordBank { get; } = new();
    public ObservableCollection<WordTokenItem> SelectedWordTokens { get; } = new();
    public ObservableCollection<MatchPairNode> LeftMatchItems { get; } = new();
    public ObservableCollection<MatchPairNode> RightMatchItems { get; } = new();
    public ObservableCollection<VocabularyItemDto> LessonVocabulary { get; } = new();

    private int? _selectedChoiceIndex;

    public LessonPlayerViewModel(
        ILocalLearningRepository learningRepository,
        ILocalWalletRepository walletRepository,
        IAnswerGradingService gradingService,
        ITextToSpeechService tts,
        IApiClient apiClient,
        Services.IAppPreferencesService appPreferences,
        Services.IAutoSyncCoordinator autoSync,
        Services.IVfDialogService dialogService,
        IRewardQueue rewardQueue,
        ISpeechRecognizer speechRecognizer,
        IPronunciationAssessor pronunciationAssessor,
        ITempAudioPlaybackService tempAudio,
        IReduceMotionService reduceMotion)
    {
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _gradingService = gradingService;
        _tts = tts;
        _apiClient = apiClient;
        _appPreferences = appPreferences;
        _autoSync = autoSync;
        _dialogService = dialogService;
        _rewardQueue = rewardQueue;
        _speechRecognizer = speechRecognizer;
        _pronunciationAssessor = pronunciationAssessor;
        _tempAudio = tempAudio;
        _reduceMotion = reduceMotion;
        IsHeartsEnabled = appPreferences.HeartsEnabled;
        Title = AppStrings.BaiHoc;
    }

    partial void OnLessonIdStringChanged(string value)
    {
        if (Guid.TryParse(value, out var id))
        {
            _ = LoadLessonAsync(id);
        }
    }

    public async Task LoadLessonAsync(Guid lessonId)
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        IsCompleted = false;

        try
        {
            _followUps.Clear();
            ResultStep = null;
            _questsBefore = ReadQuestsAsync();
            _lesson = await _learningRepository.GetLessonDetailAsync(lessonId);
            if (_lesson is null || _lesson.Exercises.Count == 0)
            {
                ErrorMessage = AppStrings.KhongTimThayNoiDungBai;
                return;
            }

            LessonTitle = _lesson.Title;
            Title = _lesson.Title;
            _currentIndex = 0;
            _correctCount = 0;
            _spokenCount = 0;
            _wrongCount = 0;
            _speakingSkipsUsed = 0;
            OnPropertyChanged(nameof(CanSkipSpeaking));
            OnPropertyChanged(nameof(SkipSpeakingButtonText));

            LessonVocabulary.Clear();
            foreach (var v in _lesson.Vocabulary)
            {
                LessonVocabulary.Add(v);
            }
            HasVocabulary = LessonVocabulary.Count > 0;
            VocabularyAddedMessage = string.Empty;

            _stopwatch.Restart();
            LoadCurrentExercise();
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheMoBaiHocBan);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void LoadCurrentExercise()
    {
        if (_lesson is null || _currentIndex >= _lesson.Exercises.Count) return;

        var ex = _lesson.Exercises[_currentIndex];
        ProgressText = $"{_currentIndex + 1} / {_lesson.Exercises.Count}";
        ProgressRatio = (double)_currentIndex / _lesson.Exercises.Count;

        Prompt = ex.Prompt;
        ExplanationText = ex.Explanation ?? string.Empty;
        SourceText = string.Empty;
        HintText = string.Empty;
        AudioTtsText = string.Empty;
        HasAudio = false;
        UserTextAnswer = string.Empty;
        SelectedSentencePreview = string.Empty;
        _selectedChoiceIndex = null;
        _selectedLeftMatch = null;
        _matchedPairs.Clear();

        IsChecked = false;
        IsChoiceMode = false;
        IsTextInputMode = false;
        IsWordOrderMode = false;
        IsMatchPairsMode = false;
        IsSpeakingMode = false;

        CleanupSpeakingSession();
        SpeakingWordScores.Clear();
        SpeakingTargetSentence = string.Empty;
        SpeakingPhonetic = string.Empty;
        SpeakingTranslationVi = string.Empty;
        SpeakingRecognizedText = string.Empty;
        SpeakingScoreLabel = string.Empty;
        SpeakingManualInput = string.Empty;
        SpeakingPermissionDeniedPermanently = false;
        _speakingPayload = null;
        _lastSpeakingResult = null;

        ChoiceItems.Clear();
        QuickFillChoices.Clear();
        WordBank.Clear();
        SelectedWordTokens.Clear();
        HasNoSelectedWords = true;
        HasSelectedWords = false;
        LeftMatchItems.Clear();
        RightMatchItems.Clear();

        _mcPayload = null;
        _translatePayload = null;
        _wordOrderPayload = null;
        _fillBlankPayload = null;
        _listenTypePayload = null;
        _listenChoosePayload = null;
        _matchPairsPayload = null;

        switch (ex.Type)
        {
            case ExerciseType.MultipleChoice:
            {
                ExerciseTypeLabel = AppStrings.TracNghiem;
                _mcPayload = JsonSerializer.Deserialize<MultipleChoicePayload>(ex.PayloadJson, JsonOptions);
                IsChoiceMode = true;
                if (_mcPayload is not null)
                {
                    if (!string.IsNullOrWhiteSpace(_mcPayload.AudioText))
                    {
                        AudioTtsText = _mcPayload.AudioText;
                        HasAudio = true;
                    }
                    for (int i = 0; i < _mcPayload.Options.Count; i++)
                    {
                        ChoiceItems.Add(new ChoiceOptionItem
                        {
                            Index = i,
                            Badge = ((char)('A' + i)).ToString(),
                            Text = _mcPayload.Options[i]
                        });
                    }
                }
                break;
            }
            case ExerciseType.ListenChoose:
            {
                ExerciseTypeLabel = AppStrings.NgheChon;
                _listenChoosePayload = JsonSerializer.Deserialize<ListenChoosePayload>(ex.PayloadJson, JsonOptions);
                IsChoiceMode = true;
                if (_listenChoosePayload is not null)
                {
                    AudioTtsText = _listenChoosePayload.TtsText;
                    HasAudio = true;
                    for (int i = 0; i < _listenChoosePayload.Options.Count; i++)
                    {
                        ChoiceItems.Add(new ChoiceOptionItem
                        {
                            Index = i,
                            Badge = ((char)('A' + i)).ToString(),
                            Text = _listenChoosePayload.Options[i]
                        });
                    }
                    _ = PlayAudioAsync();
                }
                break;
            }
            case ExerciseType.TranslateEnToVi:
            case ExerciseType.TranslateViToEn:
            {
                ExerciseTypeLabel = ex.Type == ExerciseType.TranslateEnToVi ? AppStrings.DichAnhViet : AppStrings.DichVietAnh;
                _translatePayload = JsonSerializer.Deserialize<TranslatePayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                if (_translatePayload is not null)
                {
                    SourceText = _translatePayload.SourceText;
                    HintText = _translatePayload.Hint ?? string.Empty;
                    if (ex.Type == ExerciseType.TranslateEnToVi)
                    {
                        AudioTtsText = _translatePayload.SourceText;
                        HasAudio = true;
                    }
                }
                break;
            }
            case ExerciseType.FillBlank:
            {
                ExerciseTypeLabel = AppStrings.DienVaoChoTrong;
                _fillBlankPayload = JsonSerializer.Deserialize<FillBlankPayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                if (_fillBlankPayload is not null)
                {
                    SourceText = _fillBlankPayload.SentenceWithBlank;
                    HintText = _fillBlankPayload.Hint ?? string.Empty;
                    foreach (var c in _fillBlankPayload.Choices ?? [])
                    {
                        QuickFillChoices.Add(c);
                    }
                }
                break;
            }
            case ExerciseType.ListenAndType:
            {
                ExerciseTypeLabel = AppStrings.NgheGoLai;
                _listenTypePayload = JsonSerializer.Deserialize<ListenAndTypePayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                if (_listenTypePayload is not null)
                {
                    AudioTtsText = _listenTypePayload.TtsText;
                    HasAudio = true;
                    SourceText = AppStrings.NhanNutPhatAmDeNghe;
                    _ = PlayAudioAsync();
                }
                break;
            }
            case ExerciseType.WordOrder:
            {
                ExerciseTypeLabel = AppStrings.SapXepTuThanhCau;
                _wordOrderPayload = JsonSerializer.Deserialize<WordOrderPayload>(ex.PayloadJson, JsonOptions);
                IsWordOrderMode = true;
                if (_wordOrderPayload is not null)
                {
                    SourceText = _wordOrderPayload.SourceText;
                    var allTokens = _wordOrderPayload.CorrectTokens
                        .Concat(_wordOrderPayload.DistractorTokens ?? [])
                        .OrderBy(_ => Random.Shared.Next())
                        .ToList();
                    for (int i = 0; i < allTokens.Count; i++)
                    {
                        WordBank.Add(new WordTokenItem { Id = i, Word = allTokens[i] });
                    }
                }
                break;
            }
            case ExerciseType.MatchPairs:
            {
                ExerciseTypeLabel = AppStrings.GhepCapTu;
                _matchPairsPayload = JsonSerializer.Deserialize<MatchPairsPayload>(ex.PayloadJson, JsonOptions);
                IsMatchPairsMode = true;
                if (_matchPairsPayload is not null)
                {
                    foreach (var p in _matchPairsPayload.Pairs)
                    {
                        LeftMatchItems.Add(new MatchPairNode { Key = p.Left, Text = p.Left, IsLeft = true });
                    }
                    foreach (var p in _matchPairsPayload.Pairs.OrderBy(_ => Random.Shared.Next()))
                    {
                        RightMatchItems.Add(new MatchPairNode { Key = p.Right, Text = p.Right, IsLeft = false });
                    }
                }
                break;
            }
            case ExerciseType.Speaking:
            {
                ExerciseTypeLabel = AppStrings.LuyenNoiSpeaking;
                _speakingPayload = JsonSerializer.Deserialize<SpeakingPayload>(ex.PayloadJson, JsonOptions);
                IsSpeakingMode = true;
                ShowSpeakingManualFallback = !_speechRecognizer.IsNativeSpeechSupported || !_appPreferences.SpeakingEnabled;
                if (_speakingPayload is not null)
                {
                    SpeakingTargetSentence = _speakingPayload.TargetSentence;
                    SpeakingPhonetic = _speakingPayload.Phonetic ?? string.Empty;
                    SpeakingTranslationVi = _speakingPayload.TranslationVi ?? string.Empty;
                    AudioTtsText = _speakingPayload.TargetSentence;
                    HasAudio = true;
                    SpeakingCountdownText = ShowSpeakingManualFallback
                        ? AppStrings.NhapCauBanDocVaoO
                        : string.Format(AppStrings.NhanMicroVaDocRoCauFormat, _speakingPayload.MaxDurationSeconds);
                    SpeakingWaveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
                    SpeakingWaveform.Reset();
                    RequestSpeakingWaveformInvalidate?.Invoke();
                }
                break;
            }
        }
    }

    partial void OnIsSpeakingListeningChanged(bool value) => OnPropertyChanged(nameof(SpeakingMicButtonText));
    partial void OnIsRecordingSpeakingSampleChanged(bool value) => OnPropertyChanged(nameof(SpeakingRecordButtonText));

    [RelayCommand]
    private async Task ToggleSpeakingListenAsync()
    {
        if (_speakingPayload is null || IsChecked) return;

        if (IsSpeakingListening)
        {
            await _speechRecognizer.CancelAsync();
            StopSpeakingCountdown();
            IsSpeakingListening = false;
            return;
        }

        if (!_speechRecognizer.IsNativeSpeechSupported)
        {
            ShowSpeakingManualFallback = true;
            await AssessSpeakingManualAsync();
            return;
        }

        ErrorMessage = null;
        SpeakingPermissionDeniedPermanently = false;
        IsSpeakingListening = true;
        SpeakingWaveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
        SpeakingWaveform.IsListening = true;
        StartSpeakingCountdown(_speakingPayload.MaxDurationSeconds);

        try
        {
            var stt = await _speechRecognizer.RecognizeOnceAsync(
                locale: "en-US",
                timeoutSeconds: _speakingPayload.MaxDurationSeconds,
                onRmsLevelChanged: level =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        SpeakingWaveform.Advance(level);
                        RequestSpeakingWaveformInvalidate?.Invoke();
                    });
                });

            if (!stt.IsSuccess)
            {
                ErrorMessage = UserMessageMapper.For(null, stt.ErrorMessage, AppStrings.ChuaNgheRoBanThuLai);
                SpeakingPermissionDeniedPermanently = stt.PermissionDeniedPermanently;
                if (stt.ErrorCode is "FALLBACK_MANUAL_INPUT" or "SPEECH_SERVICE_UNAVAILABLE")
                {
                    ShowSpeakingManualFallback = true;
                }
                return;
            }

            await EvaluateSpeakingTranscriptAsync(stt.Transcript);
            // Chỉ tính câu đọc đạt bằng micro; gõ tay đi đường khác
            if (_lastSpeakingResult?.IsPassed == true && IsChecked) _spokenCount++;
        }
        finally
        {
            StopSpeakingCountdown();
            IsSpeakingListening = false;
            SpeakingWaveform.Reset();
            RequestSpeakingWaveformInvalidate?.Invoke();
        }
    }

    [RelayCommand]
    private async Task AssessSpeakingManualAsync()
    {
        if (_speakingPayload is null || IsChecked) return;
        if (string.IsNullOrWhiteSpace(SpeakingManualInput))
        {
            ErrorMessage = AppStrings.HayNhapCauTiengAnhBan;
            return;
        }

        ErrorMessage = null;
        await EvaluateSpeakingTranscriptAsync(SpeakingManualInput);
    }

    [RelayCommand]
    private async Task ToggleSpeakingTempRecordAsync()
    {
        if (IsRecordingSpeakingSample)
        {
            HasSpeakingTempRecording = await _tempAudio.StopTempRecordingAsync();
            IsRecordingSpeakingSample = false;
            return;
        }

        bool started = await _tempAudio.StartTempRecordingAsync();
        IsRecordingSpeakingSample = started;
        if (!started)
        {
            ErrorMessage = AppStrings.KhongTheKhoiDongGhiAm;
        }
    }

    [RelayCommand]
    private async Task PlaySpeakingTempRecordAsync()
    {
        await _tempAudio.PlayTempRecordingAsync();
    }

    [RelayCommand]
    private void OpenSpeakingAppSettings()
    {
        AppInfo.Current.ShowSettingsUI();
    }

    [RelayCommand]
    private async Task SkipSpeakingAsync()
    {
        if (!IsSpeakingMode || IsChecked || !CanSkipSpeaking) return;

        _speakingSkipsUsed++;
        OnPropertyChanged(nameof(CanSkipSpeaking));
        OnPropertyChanged(nameof(SkipSpeakingButtonText));

        CleanupSpeakingSession();
        IsChecked = true;
        FeedbackTitle = AppStrings.DaBoQuaCauNoiNay;
        FeedbackMessage = AppStrings.BanCoTheTiepTucBai;
        FeedbackTone = ComponentTone.Warning;
        await Task.CompletedTask;
    }

    private async Task EvaluateSpeakingTranscriptAsync(string transcript)
    {
        if (_speakingPayload is null) return;

        var assessment = await _pronunciationAssessor.AssessAsync(
            _speakingPayload.TargetSentence,
            transcript,
            _speakingPayload.AcceptedVariants,
            _speakingPayload.PassScoreThreshold);

        _lastSpeakingResult = assessment;
        SpeakingRecognizedText = string.Format(AppStrings.BanDaNoiFormat, assessment.RecognizedText);
        SpeakingScoreLabel = string.Format(AppStrings.DoKhopPhatAmFormat, assessment.OverallScorePercent);

        SpeakingWordScores.Clear();
        foreach (var w in assessment.Words)
        {
            SpeakingWordScores.Add(WordScoreChipItem.FromScore(w));
        }

        if (assessment.IsPassed)
        {
            CheckAnswer();
        }
    }

    private void StartSpeakingCountdown(int seconds)
    {
        StopSpeakingCountdown();
        _speakingCountdownCts = new CancellationTokenSource();
        var token = _speakingCountdownCts.Token;

        _ = Task.Run(async () =>
        {
            for (int remaining = seconds; remaining >= 0 && !token.IsCancellationRequested; remaining--)
            {
                MainThread.BeginInvokeOnMainThread(() =>
                {
                    SpeakingCountdownText = string.Format(AppStrings.DangNgheConSFormat, remaining);
                    SpeakingWaveform.Advance(0.28);
                    RequestSpeakingWaveformInvalidate?.Invoke();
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

    private void StopSpeakingCountdown()
    {
        try
        {
            _speakingCountdownCts?.Cancel();
            _speakingCountdownCts?.Dispose();
            _speakingCountdownCts = null;
        }
        catch
        {
        }
    }

    public void CleanupSpeakingSession()
    {
        StopSpeakingCountdown();
        _ = _speechRecognizer.CancelAsync();
        _tempAudio.ClearTempRecording();
        HasSpeakingTempRecording = false;
        IsRecordingSpeakingSample = false;
        IsSpeakingListening = false;
    }

    [RelayCommand]
    private async Task PlayAudioAsync()
    {
        if (string.IsNullOrWhiteSpace(AudioTtsText)) return;
        try
        {
            await _tts.SpeakAsync(AudioTtsText);
        }
        catch
        {
            // Bỏ qua nếu thiết bị chưa cài TTS
        }
    }

    [RelayCommand]
    private void SelectChoice(ChoiceOptionItem? item)
    {
        if (item is null || IsChecked) return;
        _selectedChoiceIndex = item.Index;
        foreach (var opt in ChoiceItems)
        {
            opt.State = opt.Index == item.Index ? AnswerOptionState.Selected : AnswerOptionState.Default;
        }
    }

    [RelayCommand]
    private void PickQuickFill(string? word)
    {
        if (string.IsNullOrWhiteSpace(word) || IsChecked) return;
        UserTextAnswer = word;
    }

    [RelayCommand]
    private void ToggleWordToken(WordTokenItem? token)
    {
        if (token is null || IsChecked || token.IsSelected) return;

        token.IsSelected = true;
        SelectedWordTokens.Add(token);
        PerformHaptic(HapticFeedbackType.Click);
        SyncWordOrderState();
    }

    [RelayCommand]
    private void RemoveWordToken(WordTokenItem? token)
    {
        if (token is null || IsChecked || !token.IsSelected) return;

        token.IsSelected = false;
        SelectedWordTokens.Remove(token);
        PerformHaptic(HapticFeedbackType.Click);
        SyncWordOrderState();
    }

    public void ReorderWordToken(WordTokenItem? dragged, WordTokenItem? target)
    {
        if (dragged is null || target is null || dragged == target || IsChecked) return;

        int oldIndex = SelectedWordTokens.IndexOf(dragged);
        int newIndex = SelectedWordTokens.IndexOf(target);
        if (oldIndex < 0 || newIndex < 0 || oldIndex == newIndex) return;

        // Dùng RemoveAt + Insert thay cho Move để BindableLayout trên Android cập nhật vị trí chính xác 100%
        SelectedWordTokens.RemoveAt(oldIndex);
        SelectedWordTokens.Insert(newIndex, dragged);
        PerformHaptic(HapticFeedbackType.Click);
        SyncWordOrderState();
    }

    public void MoveWordTokenToIndex(WordTokenItem? dragged, int targetIndex)
    {
        if (dragged is null || IsChecked) return;

        int oldIndex = SelectedWordTokens.IndexOf(dragged);
        if (oldIndex < 0) return;

        int clamped = Math.Clamp(targetIndex, 0, SelectedWordTokens.Count - 1);
        if (oldIndex == clamped) return;

        SelectedWordTokens.RemoveAt(oldIndex);
        SelectedWordTokens.Insert(clamped, dragged);
        PerformHaptic(HapticFeedbackType.Click);
        SyncWordOrderState();
    }

    private void SyncWordOrderState()
    {
        SelectedSentencePreview = string.Join(" ", SelectedWordTokens.Select(t => t.Word));
        HasNoSelectedWords = SelectedWordTokens.Count == 0;
        HasSelectedWords = SelectedWordTokens.Count > 0;
    }

    [RelayCommand]
    private async Task TapMatchNodeAsync(MatchPairNode? node)
    {
        if (node is null || IsChecked || node.State is AnswerOptionState.Correct or AnswerOptionState.Matched) return;

        if (node.IsLeft)
        {
            foreach (var l in LeftMatchItems.Where(x => x.State == AnswerOptionState.Selected))
            {
                l.State = AnswerOptionState.Default;
            }
            node.State = AnswerOptionState.Selected;
            _selectedLeftMatch = node;
            return;
        }

        if (_selectedLeftMatch is null || _matchPairsPayload is null) return;

        var leftNode = _selectedLeftMatch;
        _selectedLeftMatch = null;

        var expected = _matchPairsPayload.Pairs.FirstOrDefault(p => p.Left == leftNode.Key);
        if (expected is not null && string.Equals(expected.Right, node.Key, StringComparison.OrdinalIgnoreCase))
        {
            // Ghép đúng: nháy xanh ngắn rồi ở lại dạng xám để người học còn xem
            leftNode.State = AnswerOptionState.Correct;
            node.State = AnswerOptionState.Correct;
            _matchedPairs[leftNode.Key] = node.Key;
            PerformHaptic(HapticFeedbackType.Click);

            await Task.Delay(260);
            leftNode.State = AnswerOptionState.Matched;
            node.State = AnswerOptionState.Matched;

            if (_matchedPairs.Count == _matchPairsPayload.Pairs.Count)
            {
                CheckAnswer();
            }
        }
        else
        {
            // Ghép sai: nháy đỏ báo sai rồi giữ nguyên vị trí về mặc định để ghép lại
            leftNode.State = AnswerOptionState.Wrong;
            node.State = AnswerOptionState.Wrong;
            PerformHaptic(HapticFeedbackType.LongPress);

            await Task.Delay(420);
            if (leftNode.State == AnswerOptionState.Wrong) leftNode.State = AnswerOptionState.Default;
            if (node.State == AnswerOptionState.Wrong) node.State = AnswerOptionState.Default;
        }
    }

    [RelayCommand]
    private void CheckAnswer()
    {
        if (_lesson is null || IsChecked) return;
        var ex = _lesson.Exercises[_currentIndex];
        AnswerGradeResult grade;

        switch (ex.Type)
        {
            case ExerciseType.MultipleChoice when _mcPayload is not null:
                grade = _gradingService.GradeMultipleChoice(_selectedChoiceIndex ?? -1, _mcPayload.CorrectIndex, _mcPayload.Options);
                MarkChoiceStates(_mcPayload.CorrectIndex);
                break;

            case ExerciseType.ListenChoose when _listenChoosePayload is not null:
                grade = _gradingService.GradeMultipleChoice(_selectedChoiceIndex ?? -1, _listenChoosePayload.CorrectIndex, _listenChoosePayload.Options);
                MarkChoiceStates(_listenChoosePayload.CorrectIndex);
                break;

            case ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn when _translatePayload is not null:
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _translatePayload.AcceptedAnswers);
                break;

            case ExerciseType.FillBlank when _fillBlankPayload is not null:
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _fillBlankPayload.AcceptedAnswers);
                break;

            case ExerciseType.ListenAndType when _listenTypePayload is not null:
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _listenTypePayload.AcceptedAnswers);
                break;

            case ExerciseType.WordOrder when _wordOrderPayload is not null:
                grade = _gradingService.GradeWordOrder(
                    SelectedWordTokens.Select(t => t.Word).ToList(),
                    _wordOrderPayload.CorrectTokens);
                break;

            case ExerciseType.MatchPairs when _matchPairsPayload is not null:
                grade = _gradingService.GradeMatchPairs(_matchedPairs, _matchPairsPayload.Pairs);
                break;

            case ExerciseType.Speaking when _speakingPayload is not null:
                if (_lastSpeakingResult is null)
                {
                    ErrorMessage = AppStrings.HayNhanMicroDeDocCau;
                    return;
                }
                grade = new AnswerGradeResult(
                    _lastSpeakingResult.IsPassed
                        ? (_lastSpeakingResult.OverallScorePercent >= 90 ? AnswerGradeStatus.Correct : AnswerGradeStatus.AlmostCorrect)
                        : AnswerGradeStatus.Incorrect,
                    _speakingPayload.TargetSentence,
                    $"{_lastSpeakingResult.FeedbackMessage} ({_lastSpeakingResult.OverallScorePercent:0.#}%)");
                break;

            default:
                grade = new AnswerGradeResult(AnswerGradeStatus.Correct, "", AppStrings.DaGhiNhan);
                break;
        }

        IsChecked = true;
        if (grade.Status == AnswerGradeStatus.Correct)
        {
            _correctCount++;
            FeedbackTitle = AppStrings.ChinhXac;
            FeedbackTone = ComponentTone.Success;
            PerformHaptic(HapticFeedbackType.Click);
        }
        else if (grade.Status == AnswerGradeStatus.AlmostCorrect)
        {
            _correctCount++;
            FeedbackTitle = AppStrings.GanDungChuYChinhTa;
            FeedbackTone = ComponentTone.Warning;
            PerformHaptic(HapticFeedbackType.Click);
        }
        else
        {
            _wrongCount++;
            if (IsHeartsEnabled && HeartsRemaining > 0)
            {
                HeartsRemaining--;
            }
            FeedbackTitle = IsHeartsEnabled && HeartsRemaining == 0
                ? AppStrings.HetTimChoLuotHocNay
                : AppStrings.ChuaChinhXac;
            FeedbackTone = ComponentTone.Error;
            PerformHaptic(HapticFeedbackType.LongPress);
        }

        FeedbackMessage = grade.FeedbackMessage;
    }

    private void MarkChoiceStates(int correctIndex)
    {
        foreach (var opt in ChoiceItems)
        {
            if (opt.Index == correctIndex)
                opt.State = AnswerOptionState.Correct;
            else if (opt.Index == _selectedChoiceIndex)
                opt.State = AnswerOptionState.Wrong;
            else
                opt.State = AnswerOptionState.Default;
        }
    }

    [RelayCommand]
    private async Task NextExerciseAsync()
    {
        if (_lesson is null) return;

        if (_currentIndex + 1 < _lesson.Exercises.Count)
        {
            _currentIndex++;
            LoadCurrentExercise();
            return;
        }

        await CompleteLessonAsync();
    }

    private async Task CompleteLessonAsync()
    {
        if (_lesson is null) return;
        _stopwatch.Stop();
        int durationSec = Math.Max(3, (int)_stopwatch.Elapsed.TotalSeconds);
        DurationText = TimeSpan.FromSeconds(durationSec).ToString(@"mm\:ss");
        ProgressRatio = 1.0;

        // Lấy trạng thái trước khi lưu để phát hiện mốc đạt mục tiêu ngày & tăng chuỗi streak
        var statsBefore = await _learningRepository.GetProfileStatsAsync();

        // 1. Lưu kết quả vào SQLite cục bộ ngay lập tức (Offline-First)
        var localResult = await _learningRepository.RecordAttemptLocallyAsync(
            _lesson.Id,
            _lesson.Exercises.Count,
            _correctCount,
            _wrongCount,
            durationSec,
            spokenCount: _spokenCount);

        EarnedXp = localResult.ProvisionalXpAwarded;
        AccuracyPercent = localResult.AccuracyPercent;
        CurrentStreak = localResult.UpdatedStats.CurrentStreak;
        SummarySyncStatus = AppStrings.DaLuuTrenMaySeDong;
        IsPreparingResult = true;
        IsCompleted = true;

        bool isProvisional = true;
        int finalXp = localResult.ProvisionalXpAwarded;
        int finalTodayXp = localResult.UpdatedStats.TodayXp;
        int finalDailyGoalXp = localResult.UpdatedStats.DailyGoalXp;
        int finalStreak = localResult.UpdatedStats.CurrentStreak;
        int coinsAwarded = 0;
        int gemsAwarded = 0;
        IReadOnlyList<UnlockedAchievementDto> unlockedAchievements = Array.Empty<UnlockedAchievementDto>();

        // 2. Best-effort gửi lên Backend nếu đang online & đã đăng nhập
        try
        {
            var apiRes = await _apiClient.SubmitLessonAttemptAsync(new SubmitLessonAttemptRequest(
                AttemptId: localResult.AttemptId,
                LessonId: _lesson.Id,
                TotalQuestions: _lesson.Exercises.Count,
                CorrectCount: _correctCount,
                WrongCount: _wrongCount,
                DurationSeconds: durationSec,
                SpokenCount: _spokenCount));

            if (apiRes.IsSuccess && apiRes.Value is not null)
            {
                await _learningRepository.MarkAttemptsSyncedAsync([localResult.AttemptId]);
                isProvisional = false;
                finalXp = apiRes.Value.XpAwarded;
                finalTodayXp = apiRes.Value.TodayXp;
                finalDailyGoalXp = apiRes.Value.DailyGoalXp;
                finalStreak = apiRes.Value.CurrentStreak;
                coinsAwarded = apiRes.Value.CoinsAwarded;
                gemsAwarded = apiRes.Value.GemsAwarded;
                unlockedAchievements = apiRes.Value.NewlyUnlockedAchievements;

                EarnedXp = finalXp;
                CurrentStreak = finalStreak;
                SummarySyncStatus = apiRes.Value.EventCurrencyGained > 0
                    ? string.Format(AppStrings.DaDongBoFormat, apiRes.Value.EventCurrencyGained, apiRes.Value.EventCurrencyName)
                    : AppStrings.DaDongBo;

                // Làm mới cache ví ngay sau khi máy chủ cộng thưởng xu/kim cương
                var walletRes = await _apiClient.GetWalletAsync();
                if (walletRes.IsSuccess && walletRes.Value is not null)
                {
                    await _walletRepository.SaveSnapshotAsync(walletRes.Value);
                }
            }
        }
        catch
        {
            // Tự động xếp lịch đồng bộ ngầm lại khi mạng ổn định
            _autoSync.ScheduleSync(3000);
        }

        if (isProvisional) _autoSync.ScheduleSync(3000);
        if (finalXp > 0) Services.Reminders.MarkStudied(finalStreak);

        try
        {
            await PrepareFollowUpsAsync(statsBefore.TodayXp == 0 && finalXp > 0, finalStreak, finalTodayXp, finalDailyGoalXp);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
        finally
        {
            IsPreparingResult = false;
        }

        // 3. Đưa chuỗi sự kiện ăn mừng vào RewardQueue (ưu tiên tuần tự, không chồng hiệu ứng)
        await EnqueueCompletionRewardsAsync(
            _lesson.Title,
            localResult.IsPassed,
            AccuracyPercent,
            finalXp,
            coinsAwarded,
            gemsAwarded,
            statsBefore.TodayXp,
            finalTodayXp,
            finalDailyGoalXp,
            statsBefore.CurrentStreak,
            finalStreak,
            isProvisional,
            unlockedAchievements);

        _autoSync.ScheduleSync(1500);
    }

    private async Task EnqueueCompletionRewardsAsync(
        string lessonTitle,
        bool isPassed,
        double accuracyPercent,
        int xpAwarded,
        int coinsAwarded,
        int gemsAwarded,
        int todayXpBefore,
        int todayXpAfter,
        int dailyGoalXp,
        int streakBefore,
        int streakAfter,
        bool isProvisional,
        IReadOnlyList<UnlockedAchievementDto> unlockedAchievements)
    {
        var rewards = new List<RewardEvent>();

        if (coinsAwarded > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.CoinsReceived,
                Title = string.Format(AppStrings.XuFormat, coinsAwarded),
                Subtitle = AppStrings.DaCongVaoViVinaflashCua,
                Amount = coinsAwarded,
                IconKey = "coin",
                MergeKey = "coins_total",
                IsProvisional = false
            });
        }

        if (gemsAwarded > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.GemsReceived,
                Title = string.Format(AppStrings.KimCuongFormat2, gemsAwarded),
                Subtitle = AppStrings.PhanThuongThanhTichMocChuoi,
                Amount = gemsAwarded,
                IconKey = "gem",
                MergeKey = "gems_total",
                IsProvisional = false
            });
        }

        if (dailyGoalXp > 0 && todayXpBefore < dailyGoalXp && todayXpAfter >= dailyGoalXp)
        {
            rewards.Add(RewardEvent.DailyGoalReached(dailyGoalXp, isProvisional));
        }

        if (streakAfter > streakBefore && IsStreakMilestone(streakAfter))
        {
            rewards.Add(RewardEvent.StreakMilestone(streakAfter, isProvisional));
        }

        foreach (var badge in unlockedAchievements)
        {
            rewards.Add(RewardEvent.BadgeUnlocked(badge.Code, badge.Title, badge.Description, badge.IconName));
        }

        if (rewards.Count > 0)
        {
            await _rewardQueue.EnqueueRangeAsync(rewards);
        }
    }

    private static bool IsStreakMilestone(int streakDays) =>
        streakDays is 1 or 3 or 7 or 14 or 30 or 50 or 100 or 365 ||
        (streakDays > 30 && streakDays % 30 == 0);

    [RelayCommand]
    private async Task AddVocabularyToFlashcardsAsync()
    {
        if (LessonVocabulary.Count == 0) return;
        int added = await _learningRepository.AddVocabularyToLearnedDeckAsync(LessonVocabulary);
        VocabularyAddedMessage = added > 0
            ? string.Format(AppStrings.DaThemTuMoiVaoBoFormat, added, VinaFlash.Infrastructure.Local.Repositories.SqliteLearningRepository.LearnedVocabularyDeckName)
            : AppStrings.TatCaTuVungBaiNay;
    }

    [RelayCommand]
    private async Task ExitLessonAsync()
    {
        if (!IsCompleted)
        {
            bool confirm = await _dialogService.ConfirmAsync(
                title: AppStrings.ThoatBaiHoc,
                message: AppStrings.TienDoCuaBaiHocHien,
                confirmText: AppStrings.Thoat,
                cancelText: AppStrings.HocTiep,
                isDanger: true);
            if (!confirm) return;
        }

        CleanupSpeakingSession();
        await Shell.Current.GoToAsync("..");
    }

    private void PerformHaptic(HapticFeedbackType type)
    {
        if (!_appPreferences.HapticEnabled) return;
        try
        {
            if (HapticFeedback.Default.IsSupported)
            {
                HapticFeedback.Default.Perform(type);
            }
        }
        catch
        {
            // Bỏ qua trên Windows desktop
        }
    }
}

/// <summary>Một màn trong chuỗi kết quả sau bài học.</summary>
public sealed record ResultStep(string Art, string Title, string Body);
