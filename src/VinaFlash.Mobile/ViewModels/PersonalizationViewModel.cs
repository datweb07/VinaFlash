using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Personalization;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed class AdaptiveOptionRow
{
    public string OptionText { get; }
    public AdaptiveOptionRow(string optionText) => OptionText = optionText;
}

public partial class PersonalizationViewModel : BaseViewModel
{
    private const int AdaptiveTotalQuestions = 8;

    private readonly IApiClient _apiClient;
    private IReadOnlyList<AdaptivePlacementQuestionDto> _questionBank = ProficiencyAndAdaptiveEngine.GetDefaultAdaptiveBank();
    private readonly HashSet<string> _askedQuestionIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<AdaptivePlacementAnswerDto> _adaptiveAnswers = new();
    private CefrLevel _currentAdaptiveLevel = CefrLevel.A2;
    private int _consecutiveCorrect;
    private int _consecutiveWrong;

    public event EventHandler<RadarSkillScoresDto>? RadarUpdated;
    public event EventHandler? ShareCardRequested;

    [ObservableProperty]
    private string _activeTab = "Overview";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private RadarSkillScoresDto _currentRadar = new(
        30, 30, 30, 30, 30, 30, CefrLevel.A1,
        ProficiencyAndAdaptiveEngine.GetCefrLabelVi(CefrLevel.A1),
        ProficiencyAndAdaptiveEngine.ProficiencyDisclaimerVi);

    [ObservableProperty]
    private LearningGoalType _selectedGoal = LearningGoalType.DailyCommunication;

    [ObservableProperty]
    private CefrLevel _selectedTargetCefr = CefrLevel.B1;

    [ObservableProperty]
    private int _selectedDailyMinutes = 15;

    // Adaptive Placement 2.0 state
    [ObservableProperty]
    private bool _isPlacementRunning;

    [ObservableProperty]
    private AdaptivePlacementQuestionDto? _currentQuestion;

    [ObservableProperty]
    private string _placementProgressText = string.Empty;

    [ObservableProperty]
    private string _placementDifficultyBadge = string.Empty;

    [ObservableProperty]
    private string _lastAnswerFeedback = string.Empty;

    public ObservableCollection<ProficiencyHistoryPointDto> History { get; } = new();
    public ObservableCollection<WeakTopicRecommendationDto> WeakTopics { get; } = new();
    public ObservableCollection<LessonDecayReminderDto> DecayReminders { get; } = new();
    public ObservableCollection<string> GoalFocusTopics { get; } = new();
    public ObservableCollection<AdaptiveOptionRow> CurrentOptions { get; } = new();

    public bool IsOverviewTab => ActiveTab == "Overview";
    public bool IsGoalTab => ActiveTab == "Goal";
    public bool IsPlacementTab => ActiveTab == "Placement";

    public ComponentTone OverviewTabTone => IsOverviewTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone GoalTabTone => IsGoalTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone PlacementTabTone => IsPlacementTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public ComponentTone GoalCommTone => SelectedGoal == LearningGoalType.DailyCommunication ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone GoalTravelTone => SelectedGoal == LearningGoalType.Travel ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone GoalIeltsTone => SelectedGoal == LearningGoalType.Ielts ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone GoalToeicTone => SelectedGoal == LearningGoalType.Toeic ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone GoalWorkTone => SelectedGoal == LearningGoalType.WorkCareer ? ComponentTone.Accent : ComponentTone.Neutral;

    public string OverallScoreBadge => $"{CurrentRadar.OverallScore}/100 · {CurrentRadar.CefrLabelVi}";
    public string GoalSummaryText => string.Format(AppStrings.MucTieuPhutNgayFormat, ProficiencyAndAdaptiveEngine.GetGoalLabelVi(SelectedGoal), SelectedTargetCefr, SelectedDailyMinutes);
    public string DisclaimerText => CurrentRadar.DisclaimerVi;
    public bool HasWeakTopics => WeakTopics.Count > 0;
    public bool HasDecayReminders => DecayReminders.Count > 0;
    public bool HasHistory => History.Count > 0;
    public bool IsPlacementIdle => !IsPlacementRunning;

    public PersonalizationViewModel(IApiClient apiClient)
    {
        _apiClient = apiClient;
        Title = AppStrings.TrinhDoCaNhanHoa;
        RefreshGoalTopics();
    }

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsOverviewTab));
        OnPropertyChanged(nameof(IsGoalTab));
        OnPropertyChanged(nameof(IsPlacementTab));
        OnPropertyChanged(nameof(OverviewTabTone));
        OnPropertyChanged(nameof(GoalTabTone));
        OnPropertyChanged(nameof(PlacementTabTone));
    }

    partial void OnCurrentRadarChanged(RadarSkillScoresDto value)
    {
        OnPropertyChanged(nameof(OverallScoreBadge));
        OnPropertyChanged(nameof(DisclaimerText));
        RadarUpdated?.Invoke(this, value);
    }

    partial void OnSelectedGoalChanged(LearningGoalType value)
    {
        OnPropertyChanged(nameof(GoalCommTone));
        OnPropertyChanged(nameof(GoalTravelTone));
        OnPropertyChanged(nameof(GoalIeltsTone));
        OnPropertyChanged(nameof(GoalToeicTone));
        OnPropertyChanged(nameof(GoalWorkTone));
        OnPropertyChanged(nameof(GoalSummaryText));
        RefreshGoalTopics();
    }

    public ComponentTone TargetA2Tone => TargetTone(CefrLevel.A2);
    public ComponentTone TargetB1Tone => TargetTone(CefrLevel.B1);
    public ComponentTone TargetB2Tone => TargetTone(CefrLevel.B2);

    private ComponentTone TargetTone(CefrLevel level) => SelectedTargetCefr == level ? ComponentTone.Accent : ComponentTone.Neutral;

    partial void OnSelectedTargetCefrChanged(CefrLevel value)
    {
        OnPropertyChanged(nameof(TargetA2Tone));
        OnPropertyChanged(nameof(TargetB1Tone));
        OnPropertyChanged(nameof(TargetB2Tone));
        OnPropertyChanged(nameof(GoalSummaryText));
    }
    partial void OnSelectedDailyMinutesChanged(int value) => OnPropertyChanged(nameof(GoalSummaryText));
    partial void OnIsPlacementRunningChanged(bool value) => OnPropertyChanged(nameof(IsPlacementIdle));

    [RelayCommand]
    private void SelectTab(string tab) => ActiveTab = tab;

    [RelayCommand]
    private void SelectGoalType(string goalName)
    {
        if (Enum.TryParse<LearningGoalType>(goalName, out var parsed)) SelectedGoal = parsed;
    }

    [RelayCommand]
    private void SelectTargetCefr(string cefrName)
    {
        if (Enum.TryParse<CefrLevel>(cefrName, out var parsed)) SelectedTargetCefr = parsed;
    }

    [RelayCommand]
    private void SelectDailyMinutes(string minsText)
    {
        if (int.TryParse(minsText, out int mins)) SelectedDailyMinutes = mins;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var dashTask = _apiClient.GetPersonalizationDashboardAsync();
            var bankTask = _apiClient.GetAdaptivePlacementBankAsync();
            await Task.WhenAll(dashTask, bankTask);

            if (bankTask.Result.IsSuccess && bankTask.Result.Value is { Count: > 0 })
            {
                _questionBank = bankTask.Result.Value;
            }

            if (!dashTask.Result.IsSuccess || dashTask.Result.Value is null)
            {
                // Chưa đăng nhập là lời mời, không phải lỗi
                bool guest = dashTask.Result.ErrorCode == "NOT_AUTHENTICATED";
                if (guest) StatusMessage = AppStrings.DangNhapDeDongBoLich;
                ErrorMessage = guest ? string.Empty : dashTask.Result.ErrorCode switch
                {
                    "NETWORK_ERROR" => AppStrings.DangKhongCoMangBanVan,
                    _ => dashTask.Result.UserMessage(AppStrings.KhongTaiDuocBangCaNhan)
                };
                RadarUpdated?.Invoke(this, CurrentRadar);
                return;
            }

            var d = dashTask.Result.Value;
            SelectedGoal = d.Goal.GoalType;
            SelectedTargetCefr = d.Goal.TargetCefr;
            SelectedDailyMinutes = d.Goal.DailyMinutesTarget;
            CurrentRadar = d.CurrentRadar;

            History.Clear();
            foreach (var h in d.History) History.Add(h);

            WeakTopics.Clear();
            foreach (var w in d.WeakTopics) WeakTopics.Add(w);

            DecayReminders.Clear();
            foreach (var r in d.DecayReminders) DecayReminders.Add(r);

            OnPropertyChanged(nameof(HasHistory));
            OnPropertyChanged(nameof(HasWeakTopics));
            OnPropertyChanged(nameof(HasDecayReminders));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SaveGoalAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            var res = await _apiClient.UpdateLearningGoalAsync(new UpdateLearningGoalRequest(
                SelectedGoal, SelectedTargetCefr, SelectedDailyMinutes));

            if (!res.IsSuccess)
            {
                ErrorMessage = res.UserMessage(AppStrings.KhongLuuDuocMucTieuHoc);
                return;
            }

            StatusMessage = string.Format(AppStrings.DaCapNhatMucTieuFormat, ProficiencyAndAdaptiveEngine.GetGoalLabelVi(SelectedGoal));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void StartAdaptivePlacement()
    {
        ErrorMessage = null;
        StatusMessage = string.Empty;
        LastAnswerFeedback = string.Empty;
        _askedQuestionIds.Clear();
        _adaptiveAnswers.Clear();
        _currentAdaptiveLevel = CefrLevel.A2;
        _consecutiveCorrect = 0;
        _consecutiveWrong = 0;

        IsPlacementRunning = true;
        LoadNextAdaptiveQuestion();
    }

    [RelayCommand]
    private async Task SubmitPlacementAnswerAsync(AdaptiveOptionRow? chosen)
    {
        if (chosen is null || CurrentQuestion is null || IsBusy) return;

        bool isCorrect = string.Equals(chosen.OptionText.Trim(), CurrentQuestion.CorrectAnswer.Trim(), StringComparison.OrdinalIgnoreCase);
        _adaptiveAnswers.Add(new AdaptivePlacementAnswerDto(
            CurrentQuestion.QuestionId,
            CurrentQuestion.DifficultyCefr,
            CurrentQuestion.Skill,
            isCorrect));

        if (isCorrect)
        {
            _consecutiveCorrect++;
            _consecutiveWrong = 0;
            LastAnswerFeedback = string.Format(AppStrings.ChinhXacFormat, CurrentQuestion.ExplanationVi);
        }
        else
        {
            _consecutiveWrong++;
            _consecutiveCorrect = 0;
            LastAnswerFeedback = string.Format(AppStrings.DapAnDungFormat, CurrentQuestion.CorrectAnswer, CurrentQuestion.ExplanationVi);
        }

        _currentAdaptiveLevel = ProficiencyAndAdaptiveEngine.GetNextAdaptiveDifficulty(
            _currentAdaptiveLevel, isCorrect, _consecutiveCorrect, _consecutiveWrong);

        if (_adaptiveAnswers.Count >= AdaptiveTotalQuestions)
        {
            await FinishAdaptivePlacementAsync();
            return;
        }

        LoadNextAdaptiveQuestion();
    }

    private void LoadNextAdaptiveQuestion()
    {
        var next = ProficiencyAndAdaptiveEngine.SelectNextAdaptiveQuestion(_questionBank, _askedQuestionIds, _currentAdaptiveLevel);
        if (next is null)
        {
            _ = FinishAdaptivePlacementAsync();
            return;
        }

        _askedQuestionIds.Add(next.QuestionId);
        CurrentQuestion = next;
        PlacementProgressText = string.Format(AppStrings.CauFormat, _adaptiveAnswers.Count + 1, AdaptiveTotalQuestions);
        PlacementDifficultyBadge = string.Format(AppStrings.DoKhoThichUngFormat, next.DifficultyCefr, ProficiencyAndAdaptiveEngine.GetSkillLabelVi(next.Skill));

        CurrentOptions.Clear();
        foreach (var opt in next.Options)
        {
            CurrentOptions.Add(new AdaptiveOptionRow(opt));
        }
    }

    private async Task FinishAdaptivePlacementAsync()
    {
        IsPlacementRunning = false;
        CurrentQuestion = null;

        try
        {
            IsBusy = true;
            var res = await _apiClient.SubmitAdaptivePlacementAsync(
                new SubmitAdaptivePlacementRequest(_adaptiveAnswers, SelectedGoal));

            if (res.IsSuccess && res.Value is not null)
            {
                CurrentRadar = res.Value.Proficiency;
                StatusMessage = string.Format(AppStrings.BanLamXongBaiKiemTraFormat, res.Value.Proficiency.CefrLabelVi, res.Value.Proficiency.OverallScore);
                ActiveTab = "Overview";
                await LoadAsync();
                return;
            }

            // Fallback offline
            CurrentRadar = ProficiencyAndAdaptiveEngine.EvaluateAdaptivePlacement(_adaptiveAnswers);
            StatusMessage = string.Format(AppStrings.BanLamXongBaiKiemTraFormat, CurrentRadar.CefrLabelVi, CurrentRadar.OverallScore);
            ActiveTab = "Overview";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void RequestShareCard() => ShareCardRequested?.Invoke(this, EventArgs.Empty);

    [RelayCommand]
    private async Task OpenPracticeCenterAsync() => await AppShell.Main.GoToAsync("practice-center");

    [RelayCommand]
    private async Task OpenDecayLessonAsync(LessonDecayReminderDto? reminder)
    {
        if (reminder is null) return;
        await IPlatformApplication.Current!.Services.GetRequiredService<Services.Energy.LessonGate>().EnterAsync(reminder.LessonId);
    }

    [RelayCommand]
    private async Task GoBackAsync() => await AppShell.Main.GoToAsync("..");

    private void RefreshGoalTopics()
    {
        GoalFocusTopics.Clear();
        foreach (var t in ProficiencyAndAdaptiveEngine.GetGoalFocusTopics(SelectedGoal))
        {
            GoalFocusTopics.Add(t);
        }
    }
}
