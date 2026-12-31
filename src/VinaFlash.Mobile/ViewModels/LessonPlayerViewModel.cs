using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Characters;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Services;
using VinaFlash.Application.Speaking;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Speaking;
using VinaFlash.Mobile.Services.Energy;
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
    private readonly IHapticFeedbackService _haptic;
    private readonly ISoundEffectService _sound;
    private readonly Services.IAutoSyncCoordinator _autoSync;
    private readonly Services.IVfDialogService _dialogService;
    private readonly IHomeSnapshotService? _home = IPlatformApplication.Current?.Services.GetService<IHomeSnapshotService>();

    private readonly IEnergyClient _energy = IPlatformApplication.Current!.Services.GetRequiredService<IEnergyClient>();
    private readonly LessonGate _gate = IPlatformApplication.Current!.Services.GetRequiredService<LessonGate>();
    private readonly RedoQueue<ExerciseDto> _redo = new();
    private EnergyDto? _jar;
    private int _charged;   // năng lượng đã trả cho lần vào này
    private int _energyWon; // quà đúng liên tiếp trong bài
    private int _answered;
    private int _settled;   // câu đã qua ở lượt đầu, không kể câu sai còn chờ làm lại

    /// <summary>Câu cũ lùi ra trước khi nạp câu mới.</summary>
    public Func<Task>? LeaveExercise { get; set; }

    /// <summary>Đang làm lại những câu sai ở cuối bài.</summary>
    [ObservableProperty]
    private bool _isRedo;

    /// <summary>Bạn đồng hành nói câu gốc; null thì câu chỉ có chữ.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTalker))]
    private CastMember? _talker;

    public bool HasTalker => Talker is not null;

    private ExerciseDto Now => _redo.Current ?? _lesson!.Exercises[_currentIndex];

    private Task<IReadOnlyList<QuestProgressDto>?>? _questsBefore;
    private readonly AnswerComboTracker _combo = new();

    /// <summary>Một câu vừa chấm xong; trang lo phần nhìn, tiếng và rung đã phát ngay tại đây.</summary>
    public event Action<AnswerReport>? AnswerChecked;

    /// <summary>Sang câu khác.</summary>
    public event Action? ExerciseLoaded;

    /// <summary>Học xong: số tính trên máy có ngay, bản đầy đủ tới sau khi máy chủ trả lời hoặc hết giờ chờ.</summary>
    public event Action<SummaryScreen, Task<LessonResultPlan>>? LessonFinished;

    private async Task<IReadOnlyList<QuestProgressDto>?> ReadQuestsAsync()
    {
        var result = await _apiClient.GetQuestsAsync();
        return result.IsSuccess ? result.Value : null;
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
    private readonly List<Guid> _missed = [];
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
    private ErrorCorrectionPayload? _errorPayload;
    private GuidedTranslationPayload? _guidedPayload;
    private SpeakingPayload? _speakingPayload;
    private PronunciationAssessmentResult? _lastSpeakingResult;
    private bool _speakingTyped;
    private int _speakingMisses;

    private MatchPairNode? _pickedMatch;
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
    private string _prompt = string.Empty;

    [ObservableProperty]
    private string _sourceText = string.Empty;

    partial void OnSourceTextChanged(string value) => OnPropertyChanged(nameof(HasSourceRow));
    partial void OnHintTextChanged(string value) => OnPropertyChanged(nameof(HasSourceRow));

    [ObservableProperty]
    private string _hintText = string.Empty;

    [ObservableProperty]
    private string _audioTtsText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSideAudio), nameof(HasSourceRow))]
    private bool _hasAudio;

    /// <summary>Bài nghe: loa to nằm giữa. Bài khác có tiếng thì loa nhỏ đứng cạnh câu gốc.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSideAudio), nameof(HasSourceRow), nameof(CanSkipListening))]
    private bool _isListening;

    public bool HasSideAudio => HasAudio && !IsListening;
    public bool HasSourceRow => HasSideAudio || SourceText.Length > 0 || HintText.Length > 0;

    /// <summary>Chưa trả lời thì nút kiểm tra mờ đi. Ghép cặp tự chấm khi nối xong nên không có nút.</summary>
    public bool CanCheck => IsChoiceMode ? _selectedChoiceIndex is not null
        : Blank is not null ? Blank.IsComplete
        : IsTextInputMode ? !string.IsNullOrWhiteSpace(UserTextAnswer)
        : IsWordOrderMode ? HasSelectedWords
        : !IsSpeakingMode || _lastSpeakingResult is not null;

    public bool ShowCheckButton => !IsChecked && (IsChoiceMode || IsBlankMode || IsTextInputMode || IsWordOrderMode || IsSpeakingMode);

    private readonly PhraseWheel _praise = PhraseWheel.Parse(AppStrings.LoiKhen);
    private readonly PhraseWheel _praiseEars = PhraseWheel.Parse(AppStrings.LoiKhenNghe);
    private readonly PhraseWheel _praiseWriting = PhraseWheel.Parse(AppStrings.LoiKhenViet);
    private readonly PhraseWheel _praiseVoice = PhraseWheel.Parse(AppStrings.LoiKhenNoi);
    private readonly PhraseWheel _comfort = PhraseWheel.Parse(AppStrings.LoiDongVien);

    /// <summary>Câu điền từ đang làm; dạng khác thì trống.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBlankMode), nameof(ShowCheckButton), nameof(CanCheck))]
    private BlankFill? _blank;

    public bool IsBlankMode => Blank is not null;

    // Exercise mode visibility flags
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckButton))]
    private bool _isChoiceMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckButton))]
    private bool _isTextInputMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckButton))]
    private bool _isWordOrderMode;

    [ObservableProperty]
    private bool _isMatchPairsMode;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckButton))]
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
    /// <summary>Câu này trả lời bằng tiếng Việt; mọi kiểu gõ khác đều là tiếng Anh.</summary>
    public bool IsAnswerVietnamese => Now.Type == ExerciseType.TranslateEnToVi;

    public bool CanSkipSpeaking => _redo.Current is not null || WithoutSpeaking() is not null || _speakingSkipsUsed < SpeakingFeatureSettings.Default.MaxSkipSpeakingPerLesson;
    public string SkipSpeakingButtonText => AppStrings.KhongNoiDuocLucNay;

    public ObservableCollection<WordScoreChipItem> SpeakingWordScores { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheck))]
    private string _userTextAnswer = string.Empty;

    [ObservableProperty]
    private string _selectedSentencePreview = string.Empty;

    [ObservableProperty]
    private bool _hasNoSelectedWords = true;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanCheck))]
    private bool _hasSelectedWords;

    // Feedback state
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowCheckButton), nameof(CanSkipListening))]
    private bool _isChecked;

    [ObservableProperty]
    private string _explanationText = string.Empty;

    // Completion / Summary state
    [ObservableProperty]
    private bool _isCompleted;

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
        IReduceMotionService reduceMotion,
        IHapticFeedbackService haptic,
        ISoundEffectService sound)
    {
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _gradingService = gradingService;
        _tts = tts;
        _apiClient = apiClient;
        _appPreferences = appPreferences;
        _haptic = haptic;
        // Nạp sẵn tiếng khi vào bài để lúc chấm là kêu ngay
        _sound = sound;
        sound.Preload();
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
            // Thưởng còn chờ thì để tới lúc học xong, không chen ngang bài
            await _rewardQueue.PausePresentationAsync();
            _combo.Reset();
            _redo.Clear();
            IsRedo = false;
            _charged = _energyWon = _answered = _settled = 0;
            _questsBefore = ReadQuestsAsync();
            _lesson = await _learningRepository.GetLessonDetailAsync(lessonId);
            // Câu app chưa biết làm hoặc dữ liệu hỏng thì bỏ ngay từ đầu, để tổng số câu và điểm vẫn công bằng
            if (_lesson is not null) _lesson = _lesson with { Exercises = [.. _lesson.Exercises.Where(e => ExerciseInput.IsPlayable(e.Type, e.PayloadJson))] };
            // Máy không nghe được người nói: câu luyện nói ở đó chỉ còn một nút micro bấm không ra gì
            if (_lesson is not null && !_speechRecognizer.IsNativeSpeechSupported && _lesson.Exercises.Any(e => e.Type != ExerciseType.Speaking))
                _lesson = _lesson with { Exercises = [.. _lesson.Exercises.Where(e => e.Type != ExerciseType.Speaking)] };
            if (_lesson is null || _lesson.Exercises.Count == 0)
            {
                ErrorMessage = AppStrings.KhongTimThayNoiDungBai;
                await GiveBackAsync(lessonId, _gate.Take(lessonId)?.Charged ?? 0);
                return;
            }

            // Vào từ lộ trình thì đã trả ở đó rồi; vào từ lối khác thì trả ở đây, đúng một lần
            var pass = _gate.Take(lessonId) ?? await _energy.StartLessonAsync(lessonId);
            if (!pass.Allowed)
            {
                await AppShell.Main.GoToAsync("..");
                _ = EnergySheet.ShowAsync(ranOut: true);
                return;
            }

            (_jar, _charged) = (pass.Energy, pass.Charged);

            if (_lesson.Exercises.Any(e => e.Type == ExerciseType.Speaking) && _appPreferences.SpeakingEnabled) _speechRecognizer.Prepare();
            if (OperatingSystem.IsAndroid()) _tts.Prepare();
            LessonTitle = _lesson.Title;
            Title = _lesson.Title;
            _currentIndex = 0;
            _correctCount = 0;
            _spokenCount = 0;
            _wrongCount = 0;
            _missed.Clear();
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
            await GiveBackAsync(lessonId, _charged);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Bài hỏng hoặc chưa làm gì mà thoát: trả lại phần đã trừ ở lần vào này.</summary>
    private async Task GiveBackAsync(Guid lessonId, int charged)
    {
        if (await RefundAsync(lessonId, charged)) SayGivenBack(charged);
    }

    private async Task<bool> RefundAsync(Guid lessonId, int charged)
    {
        if (charged <= 0 || !await _energy.RefundAsync(lessonId)) return false;
        _charged = 0;
        return true;
    }

    private static void SayGivenBack(int charged) =>
        IPlatformApplication.Current?.Services.GetService<Services.IVfOverlayService>()?.Toast(string.Format(AppStrings.DaTraLaiNangLuongFormat, charged), Components.ToastTone.Info);

    /// <summary>Thanh chỉ tiến khi một câu đã qua hẳn; câu sai phải làm lại xong mới tính.</summary>
    private double Travelled() => Math.Min(1, (double)(_settled + _redo.Settled) / _lesson!.Exercises.Count);

    private void LoadCurrentExercise()
    {
        if (_lesson is null || (_redo.Current is null && _currentIndex >= _lesson.Exercises.Count)) return;

        var ex = Now;
        IsRedo = _redo.Current is not null;
        ProgressText = IsRedo ? AppStrings.LamLai : $"{_currentIndex + 1} / {_lesson.Exercises.Count}";
        ProgressRatio = Travelled();
        Talker = ex.Type is ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn or ExerciseType.GuidedTranslation ? Cast.All[_currentIndex % Cast.All.Count] : null;

        Prompt = ex.Prompt;
        ExplanationText = ex.Explanation ?? string.Empty;
        SourceText = string.Empty;
        HintText = string.Empty;
        AudioTtsText = string.Empty;
        HasAudio = false;
        UserTextAnswer = string.Empty;
        SelectedSentencePreview = string.Empty;
        _selectedChoiceIndex = null;
        _pickedMatch = null;
        _matchedPairs.Clear();

        IsChecked = false;
        IsListening = ex.Type is ExerciseType.ListenChoose or ExerciseType.ListenAndType;
        IsChoiceMode = false;
        IsTextInputMode = false;
        Blank = null;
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
        _speakingMisses = 0;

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
        _errorPayload = null;
        _guidedPayload = null;

        switch (ex.Type)
        {
            case ExerciseType.MultipleChoice:
            {
                _mcPayload = JsonSerializer.Deserialize<MultipleChoicePayload>(ex.PayloadJson, JsonOptions)?.Shuffled();
                IsChoiceMode = true;
                if (_mcPayload is not null)
                {
                    if (!string.IsNullOrWhiteSpace(_mcPayload.AudioText) && !_mcPayload.AudioRevealsAnswer())
                    {
                        AudioTtsText = _mcPayload.AudioText;
                        HasAudio = true;
                        _ = PlayAudioAsync();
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
                _listenChoosePayload = JsonSerializer.Deserialize<ListenChoosePayload>(ex.PayloadJson, JsonOptions)?.Shuffled();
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
                _fillBlankPayload = JsonSerializer.Deserialize<FillBlankPayload>(ex.PayloadJson, JsonOptions);
                if (_fillBlankPayload is not null)
                {
                    HintText = _fillBlankPayload.Hint ?? string.Empty;
                    var blank = new BlankFill(_fillBlankPayload);
                    blank.Changed += () =>
                    {
                        if (!blank.IsTyping) SnapWord();
                        OnPropertyChanged(nameof(CanCheck));
                    };
                    Blank = blank;
                }
                break;
            }
            case ExerciseType.ListenAndType:
            {
                _listenTypePayload = JsonSerializer.Deserialize<ListenAndTypePayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                if (_listenTypePayload is not null)
                {
                    AudioTtsText = _listenTypePayload.TtsText;
                    HasAudio = true;
                    _ = PlayAudioAsync();
                }
                break;
            }
            case ExerciseType.ErrorCorrection:
            {
                _errorPayload = JsonSerializer.Deserialize<ErrorCorrectionPayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                SourceText = _errorPayload?.IncorrectSentence ?? string.Empty;
                HintText = _errorPayload?.HintVi ?? string.Empty;
                break;
            }
            case ExerciseType.GuidedTranslation:
            {
                _guidedPayload = JsonSerializer.Deserialize<GuidedTranslationPayload>(ex.PayloadJson, JsonOptions);
                IsTextInputMode = true;
                SourceText = _guidedPayload?.SourceTextVi ?? string.Empty;
                foreach (var phrase in _guidedPayload?.HintWordsEn ?? [])
                {
                    QuickFillChoices.Add(phrase);
                }
                break;
            }
            case ExerciseType.WordOrder:
            {
                _wordOrderPayload = JsonSerializer.Deserialize<WordOrderPayload>(ex.PayloadJson, JsonOptions);
                IsWordOrderMode = true;
                if (_wordOrderPayload is not null)
                {
                    SourceText = _wordOrderPayload.SourceText;
                    var allTokens = _wordOrderPayload.ShuffledTokens();
                    for (int i = 0; i < allTokens.Count; i++)
                    {
                        WordBank.Add(new WordTokenItem { Id = i, Word = allTokens[i] });
                    }
                }
                break;
            }
            case ExerciseType.MatchPairs:
            {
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
                    ShowSpeakingHint();
                    SpeakingWaveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
                    SpeakingWaveform.Reset();
                    RequestSpeakingWaveformInvalidate?.Invoke();
                }
                break;
            }
        }

        OnPropertyChanged(nameof(CanCheck));
        OnPropertyChanged(nameof(CanSkipSpeaking));
        OnPropertyChanged(nameof(CanSkipListening));
        ExerciseLoaded?.Invoke();
    }

    partial void OnIsSpeakingListeningChanged(bool value) => OnPropertyChanged(nameof(SpeakingMicButtonText));
    partial void OnIsRecordingSpeakingSampleChanged(bool value) => OnPropertyChanged(nameof(SpeakingRecordButtonText));

    [RelayCommand(AllowConcurrentExecutions = HeardWords.CanStop)]
    private async Task ToggleSpeakingListenAsync()
    {
        if (_speakingPayload is null || IsChecked) return;

        if (IsSpeakingListening)
        {
            if (HeardWords.StopKeepsWords)
            {
                // Lượt nghe đang chạy tự chấm phần đã nghe rồi tự dọn
                await _speechRecognizer.StopAsync();
                return;
            }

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
        _sound.Play(SoundEffect.RecordStart);
        _haptic.Play(HapticEffect.Select);
        SpeakingWaveform.ReduceMotion = _reduceMotion.IsReduceMotionEnabled;
        SpeakingWaveform.IsListening = true;
        int seconds = _speakingPayload.MaxDurationSeconds;
        bool open = !HeardWords.TellsWhenOpen;
        if (open) StartSpeakingCountdown(seconds);
        else SpeakingCountdownText = AppStrings.DangMoMicro;

        try
        {
            var stt = await _speechRecognizer.ReadAloudAsync(
                _speakingPayload.TargetSentence,
                seconds,
                level =>
                {
                    MainThread.BeginInvokeOnMainThread(() =>
                    {
                        if (!IsSpeakingListening) return;
                        if (!open)
                        {
                            // Micro mở thật rồi mới đếm giờ và mời nói
                            open = true;
                            StartSpeakingCountdown(seconds);
                        }

                        SpeakingWaveform.Advance(level);
                        RequestSpeakingWaveformInvalidate?.Invoke();
                    });
                });

            if (!stt.IsSuccess)
            {
                // Rời câu này giữa chừng thì câu báo không được rơi sang câu sau
                if (stt.ErrorCode == "CANCELLED" && !IsSpeakingMode) return;
                ErrorMessage = HeardWords.Why(stt, AppStrings.ChuaNgheRoBanThuLai);
                SpeakingPermissionDeniedPermanently = stt.PermissionDeniedPermanently;
                if (HeardWords.NeedsTyping(stt) || MissedSpeaking(stt.ErrorCode != "CANCELLED"))
                {
                    ShowSpeakingManualFallback = true;
                }
                return;
            }

            await EvaluateSpeakingTranscriptAsync(stt.Transcript);
            // Chỉ tính câu đọc đạt bằng micro; gõ tay đi đường khác
            if (_lastSpeakingResult?.IsPassed == true && IsChecked) _spokenCount++;
            else if (MissedSpeaking(true)) ShowSpeakingManualFallback = true;
        }
        finally
        {
            StopSpeakingCountdown();
            ShowSpeakingHint();
            IsSpeakingListening = false;
            _sound.Play(SoundEffect.RecordStop);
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
        await EvaluateSpeakingTranscriptAsync(SpeakingManualInput, typed: true);
    }

    /// <summary>Đếm lượt không qua; đủ số lượt thì mời gõ. Chỉ Windows, nơi máy hay nghe nhầm hơn.</summary>
    private bool MissedSpeaking(bool counts) => HeardWords.WordsOnly && counts && ++_speakingMisses >= HeardWords.TriesBeforeTyping;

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
            ErrorMessage = _tempAudio.Problem ?? AppStrings.KhongTheKhoiDongGhiAm;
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
        HeardWords.OpenMicSettings();
    }

    [RelayCommand]
    private async Task SkipSpeakingAsync()
    {
        if (!IsSpeakingMode || IsChecked || !CanSkipSpeaking) return;

        // Còn câu dạng khác thì bỏ luôn mọi câu nói của bài, khỏi phải bấm nhiều lần ở chỗ đông người
        if (_redo.Current is not null || WithoutSpeaking() is not null)
        {
            CleanupSpeakingSession();
            await DropAsync(e => e.Type == ExerciseType.Speaking, WithoutSpeaking(), AppStrings.DaBoCauNoi);
            return;
        }

        _speakingSkipsUsed++;
        _settled++;
        OnPropertyChanged(nameof(CanSkipSpeaking));
        OnPropertyChanged(nameof(SkipSpeakingButtonText));

        CleanupSpeakingSession();
        IsChecked = true;
        AnswerChecked?.Invoke(new AnswerReport(AnswerOutcome.Almost, new ComboStep(_combo.Count, ComboMoment.None, SoundEffect.TapSoft, _combo.Count >= AnswerComboTracker.HotFrom),
            AppStrings.DaBoQuaCauNoiNay, AppStrings.BanCoTheTiepTucBai));
    }

    /// <summary>Câu vừa trả lời, dạng có chữ để hỏi vì sao sai. Câu nói và ghép cặp thì không có gì để giải thích.</summary>
    public (ExerciseDto Exercise, string Answer)? AskableAnswer
    {
        get
        {
            if (_redo.Current is not { } ex)
            {
                if (_lesson is null || _currentIndex >= _lesson.Exercises.Count) return null;
                ex = _lesson.Exercises[_currentIndex];
            }

            string? answer = ex.Type switch
            {
                ExerciseType.MultipleChoice => _mcPayload?.Options.ElementAtOrDefault(_selectedChoiceIndex ?? -1),
                ExerciseType.ListenChoose => _listenChoosePayload?.Options.ElementAtOrDefault(_selectedChoiceIndex ?? -1),
                ExerciseType.WordOrder => string.Join(" ", SelectedWordTokens.Select(t => t.Word)),
                ExerciseType.Speaking or ExerciseType.MatchPairs => null,
                _ => UserTextAnswer
            };
            return string.IsNullOrWhiteSpace(answer) ? null : (ex, answer);
        }
    }

    private IReadOnlyList<ExerciseDto>? WithoutSpeaking() =>
        _lesson is null ? null : ListeningOff.DropSpeaking(_lesson.Exercises, _currentIndex, e => e.Type);

    /// <summary>Bỏ mọi câu không làm được lúc này, ở cả lượt đầu lẫn phần làm lại, rồi đi tiếp.</summary>
    private async Task DropAsync(Func<ExerciseDto, bool> unwanted, IReadOnlyList<ExerciseDto>? left, string notice)
    {
        bool redoing = _redo.Current is not null;
        _redo.Drop(unwanted);
        IPlatformApplication.Current?.Services.GetService<Services.IVfOverlayService>()?.Toast(notice, Components.ToastTone.Info);
        if (!redoing && left is not null)
        {
            _lesson = _lesson! with { Exercises = [.. left] };
            if (_currentIndex < left.Count)
            {
                LoadCurrentExercise();
                return;
            }
        }

        await PastTheEndAsync();
    }

    /// <summary>Chỉ mời bỏ câu nghe khi bỏ xong bài vẫn còn câu để tính điểm.</summary>
    public bool CanSkipListening => IsListening && !IsChecked && (_redo.Current is not null || WithoutListening() is not null);

    private IReadOnlyList<ExerciseDto>? WithoutListening() =>
        _lesson is null ? null : ListeningOff.Drop(_lesson.Exercises, _currentIndex, e => e.Type);

    /// <summary>Hiện không nghe được: bỏ các câu nghe còn lại, không tính đúng cũng không tính sai.</summary>
    [RelayCommand]
    private async Task SkipListeningAsync()
    {
        if (!CanSkipListening) return;
        _tts.Stop();
        await DropAsync(e => ListeningOff.NeedsEars(e.Type), WithoutListening(), AppStrings.DaBoCauNghe);
    }

    // Đợi tiếng đúng/sai xong rồi mới đọc từ vừa học
    private async Task SpeakAnswerAsync(string text)
    {
        await Task.Delay(700);
        if (!IsChecked) return;
        try { await _tts.SpeakAsync(text); }
        catch { /* Bỏ qua nếu thiết bị chưa cài TTS */ }
    }

    private async Task EvaluateSpeakingTranscriptAsync(string transcript, bool typed = false)
    {
        if (_speakingPayload is null) return;

        var assessment = await _pronunciationAssessor.AssessAsync(
            _speakingPayload.TargetSentence,
            transcript,
            _speakingPayload.AcceptedVariants,
            _speakingPayload.PassScoreThreshold);

        _lastSpeakingResult = assessment;
        _speakingTyped = typed;
        OnPropertyChanged(nameof(CanCheck));
        SpeakingRecognizedText = HeardWords.Recognized(assessment, typed);
        SpeakingScoreLabel = string.Format(HeardWords.WordsOnly ? AppStrings.MayNgheKhopFormat : AppStrings.DoKhopPhatAmFormat, assessment.OverallScorePercent);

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

    private void ShowSpeakingHint() => SpeakingCountdownText = ShowSpeakingManualFallback
        ? AppStrings.NhapCauBanDocVaoO
        : string.Format(AppStrings.NhanMicroVaDocRoCauFormat, _speakingPayload?.MaxDurationSeconds ?? 10);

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
                    if (token.IsCancellationRequested) return;
                    SpeakingCountdownText = string.Format(AppStrings.DangNgheConSFormat, remaining);
                    if (HeardWords.WordsOnly) return; // sóng âm chỉ chạy theo giọng thật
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
            if (Talker is { } who) await _tts.SpeakAsAsync(AudioTtsText, who);
            else await _tts.SpeakAsync(AudioTtsText);
        }
        catch
        {
            // Bỏ qua nếu thiết bị chưa cài TTS
        }
    }

    [RelayCommand]
    private async Task PlaySlowAsync()
    {
        if (!string.IsNullOrWhiteSpace(AudioTtsText)) await _tts.SpeakSlowlyAsync(AudioTtsText);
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

        OnPropertyChanged(nameof(CanCheck));
    }

    [RelayCommand]
    private void PickQuickFill(string? word)
    {
        if (string.IsNullOrWhiteSpace(word) || IsChecked) return;
        UserTextAnswer = GuidedTranslationPayload.Append(UserTextAnswer, word);
    }

    [RelayCommand]
    private void ToggleWordToken(WordTokenItem? token)
    {
        if (token is null || IsChecked || token.IsSelected) return;

        token.IsSelected = true;
        SelectedWordTokens.Add(token);
        SnapWord();
    }

    [RelayCommand]
    private void RemoveWordToken(WordTokenItem? token)
    {
        if (token is null || IsChecked || !token.IsSelected) return;

        token.IsSelected = false;
        SelectedWordTokens.Remove(token);
        SnapWord();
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
        SnapWord();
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
        SnapWord();
    }

    private void SnapWord()
    {
        _haptic.Play(HapticEffect.Select);
        _sound.Play(SoundEffect.WordSnap);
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

        // Bắt đầu từ cột nào cũng được; chạm ô khác cùng cột là đổi ý
        if (_pickedMatch is null || _pickedMatch.IsLeft == node.IsLeft)
        {
            if (_pickedMatch is { State: AnswerOptionState.Selected }) _pickedMatch.State = AnswerOptionState.Default;
            node.State = AnswerOptionState.Selected;
            _pickedMatch = node;
            return;
        }

        if (_matchPairsPayload is null) return;
        var leftNode = node.IsLeft ? node : _pickedMatch;
        if (node.IsLeft) node = _pickedMatch;
        _pickedMatch = null;

        var expected = _matchPairsPayload.Pairs.FirstOrDefault(p => p.Left == leftNode.Key);
        if (expected is not null && string.Equals(expected.Right, node.Key, StringComparison.OrdinalIgnoreCase))
        {
            // Ghép đúng: nháy xanh ngắn rồi ở lại dạng xám để người học còn xem
            leftNode.State = AnswerOptionState.Correct;
            node.State = AnswerOptionState.Correct;
            _matchedPairs[leftNode.Key] = node.Key;
            _haptic.Play(HapticEffect.Success);
            if (_matchedPairs.Count < _matchPairsPayload.Pairs.Count) _sound.Play(SoundEffect.WordSnap);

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
            _haptic.Play(HapticEffect.Error);
            _sound.Play(SoundEffect.Wrong);

            await Task.Delay(420);
            if (leftNode.State == AnswerOptionState.Wrong) leftNode.State = AnswerOptionState.Default;
            if (node.State == AnswerOptionState.Wrong) node.State = AnswerOptionState.Default;
        }
    }

    [RelayCommand]
    private void CheckAnswer()
    {
        if (_lesson is null || IsChecked) return;
        var ex = Now;
        bool redoing = _redo.Current is not null;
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
                UserTextAnswer = Blank?.Answer ?? string.Empty;
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _fillBlankPayload.AcceptedAnswers);
                Blank?.Grade(grade.IsAccepted);
                break;

            case ExerciseType.ListenAndType when _listenTypePayload is not null:
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _listenTypePayload.AcceptedAnswers);
                break;

            case ExerciseType.ErrorCorrection when _errorPayload is not null:
                grade = _gradingService.GradeErrorCorrection(UserTextAnswer, _errorPayload);
                break;

            case ExerciseType.GuidedTranslation when _guidedPayload is not null:
                grade = _gradingService.GradeTextAnswer(UserTextAnswer, _guidedPayload.AcceptedAnswers);
                break;

            case ExerciseType.WordOrder when _wordOrderPayload is not null:
                grade = _gradingService.GradeWordOrder(
                    SelectedWordTokens.Select(t => t.Word).ToList(),
                    _wordOrderPayload.CorrectTokens, _wordOrderPayload.AlternativeOrders);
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
                    HeardWords.InLesson(_lastSpeakingResult, _speakingTyped));
                break;

            default:
                // Đã lọc lúc mở bài nên không tới đây; nếu tới thì đi tiếp chứ không chấm bừa
                NextExerciseCommand.Execute(null);
                return;
        }

        IsChecked = true;
        var outcome = grade.Status switch
        {
            AnswerGradeStatus.Correct => AnswerOutcome.Correct,
            AnswerGradeStatus.AlmostCorrect => AnswerOutcome.Almost,
            _ => AnswerOutcome.Wrong
        };
        var combo = _combo.Record(outcome);
        _sound.Play(combo.Sound);
        if (_mcPayload is { } choice && choice.AudioRevealsAnswer()) _ = SpeakAnswerAsync(choice.AudioText!);

        // Điểm chỉ tính ở lượt đầu; làm lại là để nhớ
        _answered++;
        int gift = 0;
        if (redoing)
        {
            _redo.Record(outcome != AnswerOutcome.Wrong);
        }
        else if (outcome == AnswerOutcome.Wrong)
        {
            _wrongCount++;
            // Câu nói sai thường do micro hay chỗ ồn, bắt nói lại chỉ thêm bực
            if (ex.Type == ExerciseType.Speaking)
            {
                _settled++;
            }
            else
            {
                _redo.Miss(ex);
                _missed.Add(ex.Id);
            }
        }
        else
        {
            _correctCount++;
            _settled++;
            if (outcome == AnswerOutcome.Correct && _jar is { Enabled: true, IsUnlimited: false } jar)
            {
                _energyWon += gift = EnergyMath.RollCombo(jar.Rules, combo.Count, _energyWon, Random.Shared);
            }
        }

        string title;
        if (outcome == AnswerOutcome.Wrong)
        {
            if (IsHeartsEnabled && HeartsRemaining > 0) HeartsRemaining--;
            title = IsHeartsEnabled && HeartsRemaining == 0 ? AppStrings.HetTimChoLuotHocNay : _comfort.Next();
            _haptic.Play(HapticEffect.Error);
        }
        else
        {
            title = outcome == AnswerOutcome.Correct ? Praise(ex.Type) : ex.Type == ExerciseType.Speaking ? AppStrings.GanDungRoi : AppStrings.GanDungChuYChinhTa;
            _haptic.Play(outcome == AnswerOutcome.Correct ? HapticEffect.Success : HapticEffect.Warning);
        }

        ProgressRatio = Travelled();

        // Đúng thì tiêu đề đã nói đủ; bài nói luôn kèm điểm phát âm; còn lại chỉ cần đáp án
        string message = ex.Type == ExerciseType.Speaking ? grade.FeedbackMessage
            : outcome == AnswerOutcome.Correct || grade.CanonicalAnswer.Length == 0 ? string.Empty
            : string.Format(AppStrings.DapAnFormat, grade.CanonicalAnswer);
        var marks = outcome == AnswerOutcome.Almost && (IsTextInputMode || IsBlankMode) ? AnswerDiff.Mark(UserTextAnswer, grade.CanonicalAnswer) : null;
        AnswerChecked?.Invoke(new AnswerReport(outcome, combo, title, message, ExplanationText, marks, gift));
    }

    /// <summary>Cứ hai câu đúng thì một câu được khen đúng việc vừa làm: nghe, viết hay nói.</summary>
    private string Praise(ExerciseType type)
    {
        var special = ListeningOff.NeedsEars(type) ? _praiseEars : type == ExerciseType.Speaking ? _praiseVoice : IsTextInputMode ? _praiseWriting : _praise;
        return (_correctCount % 2 == 1 ? special : _praise).Next();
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

        if (_redo.Current is null && _currentIndex + 1 < _lesson.Exercises.Count)
        {
            _currentIndex++;
            await OpenExerciseAsync();
            return;
        }

        await PastTheEndAsync();
    }

    /// <summary>Hết lượt đầu: làm lại câu sai, hết câu sai mới xong bài.</summary>
    private async Task PastTheEndAsync()
    {
        if (_redo.Next() is null) await CompleteLessonAsync();
        else await OpenExerciseAsync();
    }

    private async Task OpenExerciseAsync()
    {
        if (LeaveExercise is { } leave) await leave();
        LoadCurrentExercise();
    }

    // Máy chủ chậm hơn mức này thì cho người học đi tiếp; phần tới muộn sẽ hiện ở hàng đợi thưởng
    private static readonly TimeSpan ServerPatience = TimeSpan.FromSeconds(6);

    private async Task CompleteLessonAsync()
    {
        if (_lesson is null || IsCompleted) return;
        IsCompleted = true; // chạm nút hai lần liền không lưu hai lượt học
        try
        {
            await FinishLessonAsync(_lesson);
        }
        catch (Exception ex)
        {
            // Chưa lưu được trên máy: ở lại câu cuối để thử lại, không để màn hình trống
            IsCompleted = false;
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.BanThuLaiSauNhe);
        }
    }

    private async Task FinishLessonAsync(LessonDetailDto lesson)
    {
        _stopwatch.Stop();
        int seconds = Math.Max(3, (int)_stopwatch.Elapsed.TotalSeconds);
        var before = await _learningRepository.GetProfileStatsAsync();

        // 1. Lưu trên máy trước: mất mạng vẫn có kết quả
        var local = await _learningRepository.RecordAttemptLocallyAsync(
            lesson.Id, lesson.Exercises.Count, _correctCount, _wrongCount, seconds, spokenCount: _spokenCount, energyWon: _energyWon, missedExerciseIds: _missed);
        var after = local.UpdatedStats;
        var today = after.LastStudyDateLocal ?? new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, after.TimeZoneId);
        var outcome = new LessonOutcome
        {
            Xp = local.ProvisionalXpAwarded,
            AccuracyPercent = local.AccuracyPercent,
            Seconds = seconds,
            Today = today,
            IsFirstOfDay = before.TodayXp == 0 && local.ProvisionalXpAwarded > 0,
            StreakBefore = before.CurrentStreak,
            StreakAfter = after.CurrentStreak,
            StudyDays = await ReadWeekAsync(today),
            TodayXpBefore = before.TodayXp,
            TodayXpAfter = after.TodayXp,
            DailyGoalXp = after.DailyGoalXp,
            Fixed = _redo.Fixed
        };

        // 2. Hỏi máy chủ trong lúc màn tổng kết đang diễn
        LessonFinished?.Invoke(LessonResultPlanner.Build(outcome).Summary, PlanAsync(lesson, local.AttemptId, outcome));
    }

    private async Task<LessonResultPlan> PlanAsync(LessonDetailDto lesson, Guid attemptId, LessonOutcome local)
    {
        var final = local;
        var server = AskServerAsync(lesson, attemptId, local);
        if (await Task.WhenAny(server, Task.Delay(ServerPatience)) == server) final = await server;
        else _ = QueueLateRewardsAsync(server);

        if (final.Xp > 0) Services.Reminders.MarkStudied(final.StreakAfter);
        _autoSync.ScheduleSync(final.IsProvisional ? 3000 : 1500);
        if (final.FreezeUsed) _appPreferences.LastFreezeShown = final.Today.AddDays(-1);
        return LessonResultPlanner.Build(final);
    }

    /// <summary>Gửi lượt học và đọc mọi thứ nó mang lại. Không bao giờ ném lỗi: hỏng chỗ nào thì thiếu chỗ đó.</summary>
    private async Task<LessonOutcome> AskServerAsync(LessonDetailDto lesson, Guid attemptId, LessonOutcome local)
    {
        LessonOutcome outcome;
        try
        {
            var result = await _apiClient.SubmitLessonAttemptAsync(new SubmitLessonAttemptRequest(
                AttemptId: attemptId,
                LessonId: lesson.Id,
                TotalQuestions: lesson.Exercises.Count,
                CorrectCount: _correctCount,
                WrongCount: _wrongCount,
                DurationSeconds: local.Seconds,
                SpokenCount: _spokenCount,
                EnergyWon: _energyWon,
                MissedExerciseIds: [.. _missed]));
            if (!result.IsSuccess || result.Value is not { } saved) return await KeepGiftAsync();

            await _learningRepository.MarkAttemptsSyncedAsync([attemptId]);
            outcome = local with
            {
                IsProvisional = false,
                Xp = saved.XpAwarded,
                TodayXpAfter = saved.TodayXp,
                DailyGoalXp = saved.DailyGoalXp,
                IsFirstOfDay = local.TodayXpBefore == 0 && saved.XpAwarded > 0,
                StreakAfter = saved.CurrentStreak,
                FreezeUsed = saved.StreakFreezeUsed,
                Coins = saved.CoinsAwarded,
                Gems = saved.GemsAwarded,
                Energy = saved.EnergyAwarded,
                Badges = saved.NewlyUnlockedAchievements,
                Event = saved.EventCurrencyGained > 0 ? new ResultEvent(AppStrings.SuKienTheoMua, saved.EventCurrencyGained, saved.EventCurrencyName ?? string.Empty) : null
            };
        }
        catch (Exception ex)
        {
            Debug.WriteLine(ex.Message);
            return await KeepGiftAsync();
        }

        // Đã lưu xong: đọc thêm ví, nhiệm vụ, sự kiện. Thiếu phần nào cũng không làm mất phần thưởng ở trên
        await Task.WhenAll(TryAsync(SaveWalletAsync), TryAsync(ReadHomeAsync), TryAsync(CompareQuestsAsync), TryAsync(() => _energy.RefreshAsync()));
        if (!_appPreferences.ShowEventResults) outcome = outcome with { Event = null };
        return outcome;

        // Lượt học chưa tới máy chủ: quà vào bình trên máy trước, đồng bộ sau
        async Task<LessonOutcome> KeepGiftAsync() => local with { Energy = await _energy.AddComboAsync(_energyWon) };

        async Task SaveWalletAsync()
        {
            var wallet = await _apiClient.GetWalletAsync();
            if (wallet.Value is { } latest) await _walletRepository.SaveSnapshotAsync(latest);
        }

        async Task CompareQuestsAsync()
        {
            if (_questsBefore is null || await _questsBefore is not { } before) return;
            var after = await ReadQuestsAsync();
            outcome = outcome with { QuestsBefore = before, QuestsAfter = after };
        }

        async Task ReadHomeAsync()
        {
            if (_home is null) return;
            var snapshot = await _home.RefreshAsync(force: true);
            var named = snapshot?.ActiveEvents.FirstOrDefault(e => e.CurrencyName == outcome.Event?.Currency);
            if (named is not null && outcome.Event is { } earned) outcome = outcome with { Event = earned with { Name = named.Name, CurrencyCode = named.CurrencyCode } };
        }

        static async Task TryAsync(Func<Task> work)
        {
            try
            {
                await work();
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
            }
        }
    }

    /// <summary>Những ngày đã học trong tuần này; tuần vắt qua hai tháng thì đọc cả hai.</summary>
    private async Task<IReadOnlyCollection<DateOnly>> ReadWeekAsync(DateOnly today)
    {
        var days = new HashSet<DateOnly>(await _learningRepository.GetStudyDaysAsync(today.Year, today.Month));
        var start = today.AddDays(-6);
        if (start.Month != today.Month) days.UnionWith(await _learningRepository.GetStudyDaysAsync(start.Year, start.Month));
        return days;
    }

    /// <summary>
    /// Máy chủ trả lời sau khi chuỗi kết quả đã chốt: xu, kim cương, huy hiệu chưa được hiện nên đưa vào hàng đợi thưởng.
    /// Đường này và chuỗi kết quả loại trừ nhau, không phần thưởng nào hiện hai lần.
    /// </summary>
    private async Task QueueLateRewardsAsync(Task<LessonOutcome> server)
    {
        var late = await server;
        var rewards = new List<RewardEvent>();
        if (late.Coins > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.CoinsReceived,
                Title = string.Format(AppStrings.XuFormat, late.Coins),
                Subtitle = AppStrings.DaCongVaoViVinaflashCua,
                Amount = late.Coins,
                IconKey = "coin",
                MergeKey = "coins_total"
            });
        }

        if (late.Gems > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.GemsReceived,
                Title = string.Format(AppStrings.KimCuongFormat2, late.Gems),
                Subtitle = AppStrings.PhanThuongThanhTichMocChuoi,
                Amount = late.Gems,
                IconKey = "gem",
                MergeKey = "gems_total"
            });
        }

        rewards.AddRange(late.Badges.Select(b => RewardEvent.BadgeUnlocked(b.Code, b.Title, b.Description, b.IconName)));
        if (rewards.Count > 0) await _rewardQueue.EnqueueRangeAsync(rewards);
    }

    /// <summary>Đã rời hẳn bài học: những phần thưởng đang chờ được phép hiện.</summary>
    public Task ReleaseRewardsAsync() => _rewardQueue.ResumePresentationAsync();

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
        int givenBack = 0;
        if (!IsCompleted)
        {
            bool untouched = _answered == 0;
            if (!untouched || _charged > 0)
            {
                string note = untouched ? string.Format(AppStrings.ThoatDuocTraLaiFormat, _charged)
                    : _jar is { Enabled: true, IsUnlimited: false } ? AppStrings.ThoatQuayLaiKhongTonThem
                    : AppStrings.TienDoCuaBaiHocHien;
                if (!await LeaveLessonSheet.AskAsync(note)) return;
            }

            int charged = _charged;
            if (untouched && Guid.TryParse(LessonIdString, out var id) && await RefundAsync(id, charged)) givenBack = charged;
        }

        CleanupSpeakingSession();
        await AppShell.Main.GoToAsync("..");
        // Dòng báo nằm trên trang đang mở: báo trước khi về thì nó mất theo trang bài học
        if (givenBack > 0) SayGivenBack(givenBack);
    }

}

