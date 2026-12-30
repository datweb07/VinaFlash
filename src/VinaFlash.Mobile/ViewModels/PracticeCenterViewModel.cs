using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed partial class SkillChipOption : ObservableObject
{
    public SkillType Skill { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public double StrengthPercent { get; init; }
    public int UnresolvedMistakes { get; init; }
    public bool IsWeak { get; init; }

    [ObservableProperty]
    private bool _isSelected;

    public string Subtitle => IsWeak
        ? string.Format(AppStrings.CanOnLoiFormat, StrengthPercent, UnresolvedMistakes)
        : $"{StrengthPercent:0}%";

    public ComponentTone Tone => IsSelected
        ? ComponentTone.Accent
        : (IsWeak ? ComponentTone.Warning : ComponentTone.Neutral);

    partial void OnIsSelectedChanged(bool value) => OnPropertyChanged(nameof(Tone));
}

public sealed partial class PracticeCenterViewModel : BaseViewModel
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly IApiClient _apiClient;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IAnswerGradingService _gradingService;
    private readonly ITextToSpeechService _tts;
    private readonly IRewardQueue _rewardQueue;
    private readonly ISoundEffectService _sound;
    private readonly IHapticFeedbackService _haptic;

    private PracticeSessionDto? _activeSession;
    private int _currentQuestionIndex;
    private readonly List<PracticeAnswerItemDto> _submittedAnswers = new();
    private readonly List<VocabularyItemDto> _wrongVocabularyForSm2 = new();

    private MultipleChoicePayload? _mcPayload;
    private TranslatePayload? _translatePayload;
    private FillBlankPayload? _fillBlankPayload;
    private ListenAndTypePayload? _listenTypePayload;
    private ListenChoosePayload? _listenChoosePayload;
    private WordOrderPayload? _wordOrderPayload;
    private ErrorCorrectionPayload? _errorPayload;
    private GuidedTranslationPayload? _guidedPayload;
    private int? _selectedChoiceIndex;

    // 4 chế độ hiển thị chính của trang
    [ObservableProperty]
    private bool _isHubVisible = true;

    [ObservableProperty]
    private bool _isGrammarIntroVisible;

    [ObservableProperty]
    private bool _isPlayerVisible;

    [ObservableProperty]
    private bool _isSummaryVisible;

    // Trạng thái Hub
    [ObservableProperty]
    private bool _isOfflineMode;

    [ObservableProperty]
    private string _offlineBannerText = string.Empty;

    [ObservableProperty]
    private int _unresolvedMistakesCount;

    [ObservableProperty]
    private int _dueFlashcardsCount;

    [ObservableProperty]
    private string _dailyPracticeCapText = AppStrings.HomNay030Xp0;

    [ObservableProperty]
    private int _selectedDurationMinutes = 5;

    [ObservableProperty]
    private string _selectedTopic = AppStrings.TatCaChuDe;

    [ObservableProperty]
    private SkillType? _selectedSkill;

    // Thẻ giải thích ngữ pháp Anh-Việt trước khi làm bài
    [ObservableProperty]
    private string _grammarTipTitle = string.Empty;

    [ObservableProperty]
    private string _grammarTipBody = string.Empty;

    [ObservableProperty]
    private string _grammarTipExampleEn = string.Empty;

    [ObservableProperty]
    private string _grammarTipExampleVi = string.Empty;

    // Trạng thái Player luyện tập
    [ObservableProperty]
    private string _sessionTitle = string.Empty;

    [ObservableProperty]
    private string _questionProgressText = "1 / 5";

    [ObservableProperty]
    private double _questionProgressRatio;

    [ObservableProperty]
    private string _currentPrompt = string.Empty;

    [ObservableProperty]
    private string _currentSourceText = string.Empty;

    [ObservableProperty]
    private string _currentAudioText = string.Empty;

    [ObservableProperty]
    private bool _hasCurrentAudio;

    [ObservableProperty]
    private bool _isChoiceQuestion;

    [ObservableProperty]
    private bool _isTextQuestion;

    /// <summary>Chỉ dịch sang tiếng Việt mới cần bàn phím tiếng Việt.</summary>
    [ObservableProperty]
    private bool _isEnglishAnswer = true;

    [ObservableProperty]
    private bool _isWordOrderQuestion;

    [ObservableProperty]
    private bool _hasPickedWords;

    [ObservableProperty]
    private string _userAnswerText = string.Empty;

    [ObservableProperty]
    private bool _isQuestionChecked;

    // Tổng kết phiên
    [ObservableProperty]
    private string _summaryAccuracyText = "0%";

    [ObservableProperty]
    private string _summaryRewardText = "+0 XP · +0 Xu";

    [ObservableProperty]
    private string _summaryMistakeText = string.Empty;

    [ObservableProperty]
    private string _summarySm2BridgeText = string.Empty;

    public bool HasMistakes => UnresolvedMistakesCount > 0;
    public ComponentTone Duration5Tone => SelectedDurationMinutes == 5 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Duration10Tone => SelectedDurationMinutes == 10 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Duration15Tone => SelectedDurationMinutes == 15 ? ComponentTone.Accent : ComponentTone.Neutral;

    public ObservableCollection<SkillChipOption> SkillOptions { get; } = new();
    public ObservableCollection<string> TopicOptions { get; } = new();
    public ObservableCollection<MistakeItemDto> RecentMistakes { get; } = new();
    public ObservableCollection<ChoiceOptionItem> ChoiceItems { get; } = new();
    public ObservableCollection<WordTokenItem> WordBank { get; } = new();
    public ObservableCollection<WordTokenItem> PickedWords { get; } = new();

    public PracticeCenterViewModel(
        IApiClient apiClient,
        ILocalLearningRepository learningRepository,
        ILocalWalletRepository walletRepository,
        ITokenStorageService tokenStorage,
        IAnswerGradingService gradingService,
        ITextToSpeechService tts,
        IRewardQueue rewardQueue,
        ISoundEffectService sound,
        IHapticFeedbackService haptic)
    {
        _apiClient = apiClient;
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _tokenStorage = tokenStorage;
        _gradingService = gradingService;
        _tts = tts;
        if (OperatingSystem.IsAndroid()) _tts.Prepare(); // nạp giọng mất vài giây
        _rewardQueue = rewardQueue;
        _sound = sound;
        _haptic = haptic;
        Title = AppStrings.TrungTamTuLuyenTap;
    }

    partial void OnSelectedDurationMinutesChanged(int value)
    {
        OnPropertyChanged(nameof(Duration5Tone));
        OnPropertyChanged(nameof(Duration10Tone));
        OnPropertyChanged(nameof(Duration15Tone));
    }

    partial void OnUnresolvedMistakesCountChanged(int value) => OnPropertyChanged(nameof(HasMistakes));

    [RelayCommand]
    public async Task LoadOverviewAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        IsOfflineMode = false;

        try
        {
            var token = await _tokenStorage.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                await LoadOfflineFallbackOverviewAsync(AppStrings.BanChuaDangNhapVanCo, AppStrings.DangNhapNhanXpXu);
                return;
            }

            var overviewTask = _apiClient.GetPracticeOverviewAsync();
            var mistakesTask = _apiClient.GetPracticeMistakesAsync(10);
            await Task.WhenAll(overviewTask, mistakesTask);

            var overviewRes = overviewTask.Result;
            if (!overviewRes.IsSuccess || overviewRes.Value is null)
            {
                await LoadOfflineFallbackOverviewAsync(AppStrings.DangKhongCoMangBanLuyen, AppStrings.KhongCoMangThuongTinhSau);
                return;
            }

            var ov = overviewRes.Value;
            UnresolvedMistakesCount = ov.UnresolvedMistakesCount;
            DueFlashcardsCount = ov.DueFlashcardsCount;
            DailyPracticeCapText = string.Format(AppStrings.HomNayXpXuFormat, ov.PracticeXpEarnedToday, ov.PracticeDailyXpCap, ov.PracticeCoinsEarnedToday, ov.PracticeDailyCoinCap);

            SkillOptions.Clear();
            foreach (var s in ov.SkillStrengths.Where(Practicable))
            {
                SkillOptions.Add(new SkillChipOption
                {
                    Skill = s.Skill,
                    DisplayName = s.DisplayName,
                    StrengthPercent = s.StrengthPercent,
                    UnresolvedMistakes = s.UnresolvedMistakesCount,
                    IsWeak = s.IsWeak,
                    IsSelected = SelectedSkill == s.Skill
                });
            }

            TopicOptions.Clear();
            TopicOptions.Add(AppStrings.TatCaChuDe);
            foreach (var t in ov.AvailableTopics)
            {
                TopicOptions.Add(t);
            }

            RecentMistakes.Clear();
            if (mistakesTask.Result.IsSuccess && mistakesTask.Result.Value is not null)
            {
                foreach (var m in mistakesTask.Result.Value)
                {
                    RecentMistakes.Add(m);
                }
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheTaiTrungTamLuyen);
        }
        finally
        {
            IsBusy = false;
        }
    }

    // Câu nói cần micro, trang này không có; luyện nói nằm ở trang Nói theo mẫu
    private static bool Practicable(SkillStrengthDto skill) => skill.Skill != SkillType.Speaking;

    private async Task LoadOfflineFallbackOverviewAsync(string notice, string reward)
    {
        IsOfflineMode = true;
        OfflineBannerText = notice;
        UnresolvedMistakesCount = 0;
        DailyPracticeCapText = reward;

        SkillOptions.Clear();
        foreach (var s in PracticeSessionSelector.AnalyzeSkillStrengths(Array.Empty<SkillHistorySample>()).Where(Practicable))
        {
            SkillOptions.Add(new SkillChipOption
            {
                Skill = s.Skill,
                DisplayName = s.DisplayName,
                StrengthPercent = s.StrengthPercent,
                UnresolvedMistakes = 0,
                IsWeak = false,
                IsSelected = SelectedSkill == s.Skill
            });
        }

        TopicOptions.Clear();
        TopicOptions.Add(AppStrings.TatCaChuDe);
        RecentMistakes.Clear();
        await _learningRepository.EnsureSeededAsync();
    }

    [RelayCommand]
    private void SelectDuration(string? minutesText)
    {
        if (int.TryParse(minutesText, out int m))
        {
            SelectedDurationMinutes = m;
        }
    }

    [RelayCommand]
    private void SelectSkill(SkillChipOption? option)
    {
        if (option is null) return;
        bool nextSelected = !option.IsSelected;
        foreach (var s in SkillOptions)
        {
            s.IsSelected = false;
        }

        option.IsSelected = nextSelected;
        SelectedSkill = nextSelected ? option.Skill : null;
    }

    [RelayCommand]
    private Task StartSmartDailySessionAsync() =>
        StartSessionAsync(new PracticeSessionRequest(PracticeMode.SmartDaily, DurationMinutes: SelectedDurationMinutes));

    [RelayCommand]
    private async Task StartMistakeNotebookSessionAsync() =>
        await StartSessionAsync(new PracticeSessionRequest(PracticeMode.MistakeNotebook, Topic: await PickMistakeTopicAsync(), DurationMinutes: SelectedDurationMinutes));

    /// <summary>Người có quyền thì được chọn sửa lỗi của một chủ đề; bỏ qua hay không có quyền thì ôn tất cả như trước giờ.</summary>
    private async Task<string?> PickMistakeTopicAsync()
    {
        var services = IPlatformApplication.Current!.Services;
        if (IsOfflineMode || !services.GetRequiredService<Services.Plans.PlanStore>().Mine.MistakesByTopic) return null;
        var topics = (await _apiClient.GetPracticeMistakesAsync(100)).Value?.GroupBy(m => m.Topic).OrderByDescending(g => g.Count()).Take(12).ToList();
        if (topics is not { Count: > 1 }) return null;
        var labels = topics.Select(g => $"{g.Key} ({g.Count()})").ToList();
        string? picked = await services.GetRequiredService<Services.IVfDialogService>().ChooseAsync(AppStrings.SuaLoiTheoChuDe, labels, AppStrings.TatCaChuDe);
        return picked is null ? null : topics[labels.IndexOf(picked)].Key;
    }

    [RelayCommand]
    private Task StartUnitReviewAsync(Guid unitId) =>
        StartSessionAsync(new PracticeSessionRequest(PracticeMode.SmartDaily, DurationMinutes: SelectedDurationMinutes, UnitId: unitId));

    [RelayCommand]
    private Task StartFilteredSessionAsync()
    {
        string? topic = string.Equals(SelectedTopic, AppStrings.TatCaChuDe, StringComparison.Ordinal)
            ? null
            : SelectedTopic;

        return StartSessionAsync(new PracticeSessionRequest(
            Mode: PracticeMode.BySkillAndTopic,
            Skill: SelectedSkill,
            Topic: topic,
            DurationMinutes: SelectedDurationMinutes));
    }

    private async Task StartSessionAsync(PracticeSessionRequest request)
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            PracticeSessionDto? session = null;

            if (!IsOfflineMode)
            {
                var res = await _apiClient.BuildPracticeSessionAsync(request);
                if (res.IsSuccess && res.Value is not null)
                {
                    session = res.Value;
                }
            }

            session ??= await BuildOfflineFallbackSessionAsync(request);
            // Máy chủ bản cũ còn gửi cả câu ghép cặp và câu nói, trang này không có chỗ trả lời
            session = session with { Exercises = [.. session.Exercises.Where(e => ExerciseInput.IsPracticable(e.Type, e.PayloadJson))] };

            if (session.Exercises.Count == 0)
            {
                ErrorMessage = request.Mode == PracticeMode.MistakeNotebook
                    ? AppStrings.SoLoiSaiHienDangTrong
                    : AppStrings.ChuaCoCauHoiPhuHop;
                return;
            }

            _activeSession = session;
            _currentQuestionIndex = 0;
            _submittedAnswers.Clear();
            _wrongVocabularyForSm2.Clear();
            SessionTitle = session.Title;

            if (session.IntroGrammarTip is not null)
            {
                GrammarTipTitle = session.IntroGrammarTip.Title;
                GrammarTipBody = session.IntroGrammarTip.Body;
                GrammarTipExampleEn = session.IntroGrammarTip.ExampleEn ?? string.Empty;
                GrammarTipExampleVi = session.IntroGrammarTip.ExampleVi ?? string.Empty;
                SwitchView(grammarIntro: true);
            }
            else
            {
                SwitchView(player: true);
                LoadCurrentQuestion();
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheKhoiTaoPhienLuyen);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task<PracticeSessionDto> BuildOfflineFallbackSessionAsync(PracticeSessionRequest request)
    {
        await _learningRepository.EnsureSeededAsync();
        var courses = await _learningRepository.GetCoursesAsync();
        var pool = new List<TaggedExerciseCandidate>();

        if (courses.Count > 0)
        {
            var detail = await _learningRepository.GetCourseDetailAsync(courses[0].Id);
            if (detail is not null)
            {
                foreach (var unit in request.UnitId is { } only ? detail.Units.Where(u => u.Id == only) : detail.Units.Take(4))
                {
                    foreach (var lesson in unit.Lessons)
                    {
                        var lessonDetail = await _learningRepository.GetLessonDetailAsync(lesson.Id);
                        if (lessonDetail is null) continue;

                        foreach (var ex in lessonDetail.Exercises)
                        {
                            var skill = PracticeSessionSelector.InferSkillFromExerciseType(ex.Type);
                            GrammarTipDto? tip = skill == SkillType.Grammar
                                ? new GrammarTipDto(
                                    AppStrings.MeoNguPhapNhanh,
                                    AppStrings.ChuYChiaDongTuTheo,
                                    "She works at a coffee shop.",
                                    AppStrings.CoAyLamViecTaiMot)
                                : null;

                            pool.Add(new TaggedExerciseCandidate(
                                ex.Id, ex.Type, ex.Prompt, ex.Explanation, ex.PayloadJson,
                                skill, CefrLevel.A1, unit.Title, tip,
                                IsUnresolvedMistake: false, MistakeWrongCount: 0, MistakeConsecutiveCorrect: 0));
                        }
                    }
                }
            }
        }

        var selected = PracticeSessionSelector.SelectQuestions(pool, request);
        return new PracticeSessionDto(
            Guid.NewGuid(),
            request.Mode,
            string.Format(AppStrings.LuyenTapTrenMayPhutFormat, request.DurationMinutes),
            request.DurationMinutes,
            selected.FirstOrDefault(x => x.GrammarTip is not null)?.GrammarTip,
            selected);
    }

    [RelayCommand]
    private void ContinueFromGrammarIntro()
    {
        SwitchView(player: true);
        LoadCurrentQuestion();
    }

    private void LoadCurrentQuestion()
    {
        if (_activeSession is null || _currentQuestionIndex >= _activeSession.Exercises.Count) return;

        var ex = _activeSession.Exercises[_currentQuestionIndex];
        QuestionProgressText = $"{_currentQuestionIndex + 1} / {_activeSession.Exercises.Count}";
        QuestionProgressRatio = (double)_currentQuestionIndex / _activeSession.Exercises.Count;
        CurrentPrompt = ex.Prompt;
        CurrentSourceText = string.Empty;
        CurrentAudioText = string.Empty;
        HasCurrentAudio = false;
        UserAnswerText = string.Empty;
        IsEnglishAnswer = ex.Type != ExerciseType.TranslateEnToVi;
        IsQuestionChecked = false;
        IsChoiceQuestion = false;
        IsTextQuestion = false;
        Blank = null;
        IsWordOrderQuestion = false;
        HasPickedWords = false;
        _selectedChoiceIndex = null;
        ChoiceItems.Clear();
        PickedWords.Clear();
        WordBank.Clear();

        _mcPayload = null;
        _translatePayload = null;
        _fillBlankPayload = null;
        _listenTypePayload = null;
        _listenChoosePayload = null;
        _wordOrderPayload = null;
        _errorPayload = null;
        _guidedPayload = null;
        CurrentHintText = string.Empty;
        HintPhrases.Clear();

        switch (ex.Type)
        {
            case ExerciseType.MultipleChoice:
                _mcPayload = JsonSerializer.Deserialize<MultipleChoicePayload>(ex.PayloadJson, JsonOptions)?.Shuffled();
                IsChoiceQuestion = true;
                if (_mcPayload is not null)
                {
                    if (!string.IsNullOrWhiteSpace(_mcPayload.AudioText) && !_mcPayload.AudioRevealsAnswer())
                    {
                        CurrentAudioText = _mcPayload.AudioText;
                        HasCurrentAudio = true;
                    }
                    for (int i = 0; i < _mcPayload.Options.Count; i++)
                    {
                        ChoiceItems.Add(new ChoiceOptionItem { Index = i, Badge = ((char)('A' + i)).ToString(), Text = _mcPayload.Options[i] });
                    }
                }
                break;

            case ExerciseType.ListenChoose:
                _listenChoosePayload = JsonSerializer.Deserialize<ListenChoosePayload>(ex.PayloadJson, JsonOptions)?.Shuffled();
                IsChoiceQuestion = true;
                if (_listenChoosePayload is not null)
                {
                    CurrentAudioText = _listenChoosePayload.TtsText;
                    HasCurrentAudio = true;
                    for (int i = 0; i < _listenChoosePayload.Options.Count; i++)
                    {
                        ChoiceItems.Add(new ChoiceOptionItem { Index = i, Badge = ((char)('A' + i)).ToString(), Text = _listenChoosePayload.Options[i] });
                    }
                }
                break;

            case ExerciseType.FillBlank:
                _fillBlankPayload = JsonSerializer.Deserialize<FillBlankPayload>(ex.PayloadJson, JsonOptions);
                if (_fillBlankPayload is not null)
                {
                    CurrentHintText = _fillBlankPayload.Hint ?? string.Empty;
                    var blank = new BlankFill(_fillBlankPayload);
                    blank.Changed += () =>
                    {
                        if (!blank.IsTyping)
                        {
                            _haptic.Play(HapticEffect.Select);
                            _sound.Play(SoundEffect.WordSnap);
                        }

                        OnPropertyChanged(nameof(CanCheck));
                    };
                    Blank = blank;
                }

                break;

            case ExerciseType.ListenAndType:
                _listenTypePayload = JsonSerializer.Deserialize<ListenAndTypePayload>(ex.PayloadJson, JsonOptions);
                IsTextQuestion = true;
                CurrentAudioText = _listenTypePayload?.TtsText ?? string.Empty;
                HasCurrentAudio = !string.IsNullOrWhiteSpace(CurrentAudioText);
                CurrentSourceText = AppStrings.NgheVaGoLaiCauTieng;
                break;

            case ExerciseType.WordOrder:
                _wordOrderPayload = JsonSerializer.Deserialize<WordOrderPayload>(ex.PayloadJson, JsonOptions);
                IsWordOrderQuestion = true;
                CurrentSourceText = _wordOrderPayload?.SourceText ?? string.Empty;
                foreach (var (word, i) in (_wordOrderPayload?.ShuffledTokens() ?? []).Select((w, i) => (w, i)))
                {
                    WordBank.Add(new WordTokenItem { Id = i, Word = word });
                }
                break;

            case ExerciseType.TranslateEnToVi:
            case ExerciseType.TranslateViToEn:
                _translatePayload = JsonSerializer.Deserialize<TranslatePayload>(ex.PayloadJson, JsonOptions);
                IsTextQuestion = true;
                CurrentSourceText = _translatePayload?.SourceText ?? string.Empty;
                break;

            case ExerciseType.ErrorCorrection:
                _errorPayload = JsonSerializer.Deserialize<ErrorCorrectionPayload>(ex.PayloadJson, JsonOptions);
                IsTextQuestion = true;
                CurrentSourceText = _errorPayload?.IncorrectSentence ?? string.Empty;
                CurrentHintText = _errorPayload?.HintVi ?? string.Empty;
                break;

            case ExerciseType.GuidedTranslation:
                _guidedPayload = JsonSerializer.Deserialize<GuidedTranslationPayload>(ex.PayloadJson, JsonOptions);
                IsTextQuestion = true;
                CurrentSourceText = _guidedPayload?.SourceTextVi ?? string.Empty;
                foreach (var phrase in _guidedPayload?.HintWordsEn ?? []) HintPhrases.Add(phrase);
                break;
        }

        OnPropertyChanged(nameof(CanCheck));
        QuestionLoaded?.Invoke(_currentQuestionIndex == 0);
        if (_currentQuestionIndex == 0) _combo.Reset();
        if (HasCurrentAudio) _ = PlayQuestionAudioAsync();
    }

    /// <summary>Một câu vừa chấm xong; trang lo phần nhìn.</summary>
    public event Action<AnswerReport>? AnswerChecked;

    /// <summary>Câu mới đã sẵn sàng; true là câu đầu phiên.</summary>
    public event Action<bool>? QuestionLoaded;

    public event Action? SessionFinished;

    private readonly AnswerComboTracker _combo = new();
    private readonly PhraseWheel _praise = PhraseWheel.Parse(AppStrings.LoiKhen);
    private readonly PhraseWheel _comfort = PhraseWheel.Parse(AppStrings.LoiDongVien);

    /// <summary>Câu điền từ đang làm; dạng khác thì trống.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBlankQuestion), nameof(CanCheck))]
    private BlankFill? _blank;

    public bool IsBlankQuestion => Blank is not null;

    public bool CanCheck => IsChoiceQuestion ? _selectedChoiceIndex is not null : Blank is not null ? Blank.IsComplete : IsWordOrderQuestion ? HasPickedWords : !string.IsNullOrWhiteSpace(UserAnswerText);

    partial void OnUserAnswerTextChanged(string value) => OnPropertyChanged(nameof(CanCheck));

    [RelayCommand]
    private async Task PlayQuestionSlowAsync()
    {
        if (!string.IsNullOrWhiteSpace(CurrentAudioText)) await _tts.SpeakSlowlyAsync(CurrentAudioText);
    }

    [RelayCommand]
    private async Task PlayQuestionAudioAsync()
    {
        if (string.IsNullOrWhiteSpace(CurrentAudioText)) return;
        try { await _tts.SpeakAsync(CurrentAudioText); } catch { }
    }

    /// <summary>Chặn chạm hai lần liên tiếp vào cùng một ô khi từ còn đang bay.</summary>
    public bool CanMove(WordTokenItem token, bool fromAnswer) => !IsQuestionChecked && token.IsSelected == fromAnswer;

    public void MoveWord(WordTokenItem token)
    {
        if (IsQuestionChecked) return;
        token.IsSelected = !token.IsSelected;
        if (token.IsSelected) PickedWords.Add(token);
        else PickedWords.Remove(token);
        HasPickedWords = PickedWords.Count > 0;
        _haptic.Play(HapticEffect.Select);
        _sound.Play(SoundEffect.WordSnap);
        OnPropertyChanged(nameof(CanCheck));
    }

    [ObservableProperty]
    private string _currentHintText = string.Empty;

    /// <summary>Cụm từ gợi ý của câu dịch; chạm là nối vào câu đang gõ.</summary>
    public ObservableCollection<string> HintPhrases { get; } = new();

    [RelayCommand]
    private void PickHint(string? phrase)
    {
        if (string.IsNullOrWhiteSpace(phrase) || IsQuestionChecked) return;
        UserAnswerText = GuidedTranslationPayload.Append(UserAnswerText, phrase);
    }

    [RelayCommand]
    private void SelectChoice(ChoiceOptionItem? option)
    {
        if (option is null || IsQuestionChecked) return;
        _selectedChoiceIndex = option.Index;
        foreach (var item in ChoiceItems)
        {
            item.State = item.Index == option.Index ? AnswerOptionState.Selected : AnswerOptionState.Default;
        }

        OnPropertyChanged(nameof(CanCheck));
    }

    [RelayCommand]
    private void CheckCurrentQuestion()
    {
        if (_activeSession is null || IsQuestionChecked) return;
        var ex = _activeSession.Exercises[_currentQuestionIndex];

        AnswerGradeResult? graded = ex.Type switch
        {
            ExerciseType.MultipleChoice when _mcPayload is not null =>
                _gradingService.GradeMultipleChoice(_selectedChoiceIndex ?? -1, _mcPayload.CorrectIndex, _mcPayload.Options),
            ExerciseType.ListenChoose when _listenChoosePayload is not null =>
                _gradingService.GradeMultipleChoice(_selectedChoiceIndex ?? -1, _listenChoosePayload.CorrectIndex, _listenChoosePayload.Options),
            ExerciseType.FillBlank when _fillBlankPayload is not null =>
                _gradingService.GradeTextAnswer(Blank?.Answer, _fillBlankPayload.AcceptedAnswers),
            ExerciseType.ListenAndType when _listenTypePayload is not null =>
                _gradingService.GradeTextAnswer(UserAnswerText, _listenTypePayload.AcceptedAnswers),
            ExerciseType.WordOrder when _wordOrderPayload is not null =>
                _gradingService.GradeWordOrder(PickedWords.Select(w => w.Word).ToList(), _wordOrderPayload.CorrectTokens, _wordOrderPayload.AlternativeOrders),
            ExerciseType.TranslateEnToVi or ExerciseType.TranslateViToEn when _translatePayload is not null =>
                _gradingService.GradeTextAnswer(UserAnswerText, _translatePayload.AcceptedAnswers),
            ExerciseType.ErrorCorrection when _errorPayload is not null =>
                _gradingService.GradeErrorCorrection(UserAnswerText, _errorPayload),
            ExerciseType.GuidedTranslation when _guidedPayload is not null =>
                _gradingService.GradeTextAnswer(UserAnswerText, _guidedPayload.AcceptedAnswers),
            _ => null
        };
        if (graded is not { } grade)
        {
            // Đã lọc lúc dựng phiên nên không tới đây; nếu tới thì đi tiếp chứ không chấm bừa
            NextQuestionCommand.Execute(null);
            return;
        }

        IsQuestionChecked = true;
        bool isCorrect = grade.IsAccepted;
        Blank?.Grade(isCorrect);
        if (IsChoiceQuestion && (_mcPayload?.CorrectIndex ?? _listenChoosePayload?.CorrectIndex) is { } right)
        {
            foreach (var option in ChoiceItems)
            {
                option.State = option.Index == right ? AnswerOptionState.Correct
                    : option.Index == _selectedChoiceIndex ? AnswerOptionState.Wrong : AnswerOptionState.Default;
            }
        }

        var outcome = grade.Status switch
        {
            AnswerGradeStatus.Correct => AnswerOutcome.Correct,
            AnswerGradeStatus.AlmostCorrect => AnswerOutcome.Almost,
            _ => AnswerOutcome.Wrong
        };
        var combo = _combo.Record(outcome);
        _sound.Play(combo.Sound);
        _haptic.Play(outcome switch { AnswerOutcome.Correct => HapticEffect.Success, AnswerOutcome.Almost => HapticEffect.Warning, _ => HapticEffect.Error });
        QuestionProgressRatio = (double)(_currentQuestionIndex + 1) / _activeSession.Exercises.Count;
        string answer = outcome == AnswerOutcome.Correct || grade.CanonicalAnswer.Length == 0 ? string.Empty : string.Format(AppStrings.DapAnFormat, grade.CanonicalAnswer);
        AnswerChecked?.Invoke(new AnswerReport(outcome, combo,
            outcome switch { AnswerOutcome.Correct => _praise.Next(), AnswerOutcome.Almost => AppStrings.GanDungChuYChinhTa, _ => _comfort.Next() },
            answer, isCorrect || IsOfflineMode ? string.Empty : AppStrings.DaLuuVaoSoLoi));

        _submittedAnswers.Add(new PracticeAnswerItemDto(ex.ExerciseId, ex.Skill, ex.Topic, isCorrect));

        // Cầu nối SM-2: nếu trả lời sai câu từ vựng/dịch -> gom vào danh sách tự thêm vào bộ thẻ "Từ vựng đã học"
        if (!isCorrect && !string.IsNullOrWhiteSpace(grade.CanonicalAnswer))
        {
            string front = _fillBlankPayload?.SentenceWithBlank ?? (!string.IsNullOrWhiteSpace(CurrentSourceText) ? CurrentSourceText : ex.Prompt);
            if (front.Length <= 160 && grade.CanonicalAnswer.Length <= 200)
            {
                _wrongVocabularyForSm2.Add(new VocabularyItemDto(front, grade.CanonicalAnswer));
            }
        }
    }

    [RelayCommand]
    private async Task NextQuestionAsync()
    {
        if (_activeSession is null) return;

        if (_currentQuestionIndex + 1 < _activeSession.Exercises.Count)
        {
            _currentQuestionIndex++;
            LoadCurrentQuestion();
            return;
        }

        await FinishSessionAsync();
    }

    private async Task FinishSessionAsync()
    {
        if (_activeSession is null) return;

        int total = _submittedAnswers.Count;
        int correct = _submittedAnswers.Count(a => a.IsCorrect);
        double acc = total > 0 ? Math.Round((double)correct / total * 100.0, 1) : 0;

        SummaryAccuracyText = string.Format(AppStrings.CauDungFormat, acc, correct, total);
        SummaryRewardText = AppStrings.DangTinhPhanThuong;
        SummaryMistakeText = string.Empty;
        SummarySm2BridgeText = string.Empty;

        // Cầu nối SM-2: tự đưa các từ làm sai vào bộ thẻ "Từ vựng đã học"
        if (_wrongVocabularyForSm2.Count > 0)
        {
            int addedToSm2 = await _learningRepository.AddVocabularyToLearnedDeckAsync(_wrongVocabularyForSm2);
            if (addedToSm2 > 0)
            {
                SummarySm2BridgeText = string.Format(AppStrings.DaTuDongThemTuBanFormat, addedToSm2);
            }
        }

        if (!IsOfflineMode)
        {
            var submitRes = await _apiClient.SubmitPracticeSessionAsync(new SubmitPracticeResultRequest(
                SessionId: _activeSession.SessionId,
                Mode: _activeSession.Mode,
                Skill: SelectedSkill,
                Topic: string.Equals(SelectedTopic, AppStrings.TatCaChuDe, StringComparison.Ordinal) ? null : SelectedTopic,
                DurationMinutes: _activeSession.DurationMinutes,
                Answers: _submittedAnswers));

            if (submitRes.IsSuccess && submitRes.Value is not null)
            {
                var dto = submitRes.Value;
                SummaryRewardText = $"+{dto.XpAwarded} XP · +{dto.CoinsAwarded} Xu" +
                    (dto.EnergyAwarded > 0 ? $" · {string.Format(AppStrings.CongNangLuongFormat, dto.EnergyAwarded)}" : string.Empty) +
                    (dto.HitDailyPracticeCap ? AppStrings.DaChamTranLuyenTapHom : string.Empty);
                SummaryMistakeText = dto.NewlyResolvedMistakesCount > 0
                    ? string.Format(AppStrings.TuyetVoiBanDaKhacPhucFormat, dto.NewlyResolvedMistakesCount, dto.RemainingMistakesCount)
                    : string.Format(AppStrings.SoLoiSaiHienConCauFormat, dto.RemainingMistakesCount);

                if (dto.EnergyAwarded > 0) _ = IPlatformApplication.Current?.Services.GetRequiredService<VinaFlash.Application.Energy.IEnergyClient>().RefreshAsync();

                // Phát hiệu ứng thưởng GĐ1 & làm mới cache ví
                var rewards = new List<RewardEvent>();
                if (dto.XpAwarded > 0) rewards.Add(RewardEvent.XpGained(dto.XpAwarded, AppStrings.ThuongHoanThanhPhienLuyenTap));
                if (dto.CoinsAwarded > 0)
                {
                    rewards.Add(new RewardEvent
                    {
                        Type = RewardEventType.CoinsReceived,
                        Title = string.Format(AppStrings.XuFormat, dto.CoinsAwarded),
                        Subtitle = AppStrings.ThuongTrungTamTuLuyenTap,
                        Amount = dto.CoinsAwarded,
                        IconKey = "coin",
                        MergeKey = "practice_coins"
                    });
                }
                if (rewards.Count > 0)
                {
                    await _rewardQueue.EnqueueRangeAsync(rewards);
                }

                var walletRes = await _apiClient.GetWalletAsync();
                if (walletRes.IsSuccess && walletRes.Value is not null)
                {
                    await _walletRepository.SaveSnapshotAsync(walletRes.Value);
                }
            }
        }
        else
        {
            SummaryRewardText = AppStrings.HoanThanhPhienLuyenTap;
        }

        SwitchView(summary: true);
        _sound.Play(SoundEffect.AllDone);
        _haptic.Play(HapticEffect.Milestone);
        SessionFinished?.Invoke();
    }

    [RelayCommand]
    private async Task ReturnToHubAsync()
    {
        SwitchView(hub: true);
        await LoadOverviewAsync();
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        if (!IsHubVisible)
        {
            await ReturnToHubAsync();
            return;
        }

        await Shell.Current.GoToAsync("..");
    }

    private void SwitchView(bool hub = false, bool grammarIntro = false, bool player = false, bool summary = false)
    {
        IsHubVisible = hub;
        IsGrammarIntroVisible = grammarIntro;
        IsPlayerVisible = player;
        IsSummaryVisible = summary;
    }
}
