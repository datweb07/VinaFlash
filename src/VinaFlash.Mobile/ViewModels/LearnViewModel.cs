using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed class UnitRoadmapViewModel
{
    public Guid UnitId { get; init; }
    public int UnitNumber { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string GuideBody => string.IsNullOrWhiteSpace(Description)
        ? "Hoàn thành lần lượt các bài học trong chương này để nắm vững từ vựng và mẫu câu giao tiếp cơ bản."
        : Description;
    public string ProgressLabel { get; init; } = string.Empty;
    public List<LessonNodeViewModel> Lessons { get; init; } = new();

    // Chương lẻ màu xanh lục (#58CC02 / #58A700), Chương chẵn màu xanh lam (#1CB0F6 / #1899D6)
    public Color BannerFaceColor => UnitNumber % 2 == 1
        ? Color.FromArgb("#58CC02")
        : Color.FromArgb("#1CB0F6");

    public Color BannerShadowColor => UnitNumber % 2 == 1
        ? Color.FromArgb("#58A700")
        : Color.FromArgb("#1899D6");
}

public sealed class LessonNodeViewModel
{
    public Guid LessonId { get; init; }
    public int SortOrder { get; init; }
    public int UnitNumber { get; init; }
    public int LessonIndexInUnit { get; init; }
    public int TotalLessonsInUnit { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int XpReward { get; init; }
    public int ExerciseCount { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsUnlocked { get; init; }
    public bool IsCurrent { get; init; }
    public int BestScorePercent { get; init; }
    public Thickness PathMargin { get; init; }
    public bool ShowMascotBeside { get; init; }

    public string SheetUnitLabel => $"Chương {UnitNumber} · Bài {LessonIndexInUnit}/{TotalLessonsInUnit}";
    public string RewardPillText => $"Thưởng +{XpReward} XP";
    public string StartButtonText => $"BẮT ĐẦU +{XpReward} XP";

    public bool IsReadyNode => IsUnlocked && !IsCompleted && !IsCurrent;
    public bool IsLockedNode => !IsUnlocked;

    public Color NodeFaceColor => IsCompleted || IsCurrent
        ? Color.FromArgb("#58CC02")
        : (IsUnlocked ? Color.FromArgb("#1CB0F6") : Color.FromArgb("#E5E5E5"));

    public Color NodeShadowColor => IsCompleted || IsCurrent
        ? Color.FromArgb("#58A700")
        : (IsUnlocked ? Color.FromArgb("#1899D6") : Color.FromArgb("#AFAFAF"));

    public Color NodeIconColor => IsUnlocked
        ? Color.FromArgb("#172B32")
        : Color.FromArgb("#636363");

    public Color NodeRingColor => IsCurrent
        ? Color.FromArgb("#58CC02")
        : Colors.Transparent;
}

public sealed partial class LearnViewModel : BaseViewModel
{
    private readonly ILocalLearningRepository _learningRepository;
    private readonly IApiClient _apiClient;
    private readonly ISyncService _syncService;

    private Guid _activeCourseId;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private string _courseTitle = "Tiếng Anh";

    [ObservableProperty]
    private string _courseFullTitle = "Tiếng Anh cơ bản cho người Việt";

    [ObservableProperty]
    private string _courseLevel = "A1 - Cơ bản";

    [ObservableProperty]
    private int _totalXp;

    [ObservableProperty]
    private int _todayXp;

    [ObservableProperty]
    private int _dailyGoalXp = 30;

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private double _dailyGoalProgress;

    [ObservableProperty]
    private string _dailyGoalHeaderText = "Mục tiêu ngày: 0/30 XP";

    // Trạng thái Đồng bộ & Ngoại tuyến
    [ObservableProperty]
    private string _syncBadgeText = "Đã đồng bộ";

    [ObservableProperty]
    private ComponentTone _syncBadgeTone = ComponentTone.Success;

    [ObservableProperty]
    private bool _isOfflineBannerVisible;

    [ObservableProperty]
    private bool _isSyncingContent;

    // Trạng thái hiển thị màn hình (Loading / Empty / Full-screen Error / Content)
    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private bool _isLoadError;

    public bool ShowRoadmapContent => !IsBusy && !IsEmpty && !IsLoadError;

    // Nhiệm vụ hằng ngày trên màn Học
    [ObservableProperty]
    private string _questXpTitle = "Kiếm 20 XP";

    [ObservableProperty]
    private string _questXpLabel = "0/20 XP";

    [ObservableProperty]
    private double _questXpProgress;

    [ObservableProperty]
    private string _questLessonsLabel = "0/2";

    [ObservableProperty]
    private double _questLessonsProgress;

    // 4 BottomSheets chuẩn VinaFlash
    [ObservableProperty]
    private bool _isGoalSheetOpen;

    [ObservableProperty]
    private bool _isLessonSheetOpen;

    [ObservableProperty]
    private bool _isLockedSheetOpen;

    [ObservableProperty]
    private bool _isGuideSheetOpen;

    [ObservableProperty]
    private LessonNodeViewModel? _selectedLesson;

    [ObservableProperty]
    private UnitRoadmapViewModel? _selectedGuideUnit;

    public AnswerOptionState Goal10State => DailyGoalXp == 10 ? AnswerOptionState.Selected : AnswerOptionState.Default;
    public AnswerOptionState Goal20State => DailyGoalXp == 20 ? AnswerOptionState.Selected : AnswerOptionState.Default;
    public AnswerOptionState Goal30State => DailyGoalXp == 30 ? AnswerOptionState.Selected : AnswerOptionState.Default;
    public AnswerOptionState Goal50State => DailyGoalXp == 50 ? AnswerOptionState.Selected : AnswerOptionState.Default;

    public ObservableCollection<UnitRoadmapViewModel> Units { get; } = new();

    public LearnViewModel(
        ILocalLearningRepository learningRepository,
        IApiClient apiClient,
        ISyncService syncService)
    {
        _learningRepository = learningRepository;
        _apiClient = apiClient;
        _syncService = syncService;
        Title = "Học";
    }

    partial void OnIsEmptyChanged(bool value) => OnPropertyChanged(nameof(ShowRoadmapContent));
    partial void OnIsLoadErrorChanged(bool value) => OnPropertyChanged(nameof(ShowRoadmapContent));

    protected override void OnPropertyChanged(System.ComponentModel.PropertyChangedEventArgs e)
    {
        base.OnPropertyChanged(e);
        if (e.PropertyName == nameof(IsBusy))
        {
            OnPropertyChanged(nameof(ShowRoadmapContent));
        }
    }

    partial void OnDailyGoalXpChanged(int value)
    {
        OnPropertyChanged(nameof(Goal10State));
        OnPropertyChanged(nameof(Goal20State));
        OnPropertyChanged(nameof(Goal30State));
        OnPropertyChanged(nameof(Goal50State));

        int safeGoal = Math.Max(1, value);
        DailyGoalProgress = Math.Clamp((double)TodayXp / safeGoal, 0.0, 1.0);
        DailyGoalHeaderText = $"Mục tiêu ngày: {TodayXp}/{safeGoal} XP";
        QuestXpTitle = $"Kiếm {safeGoal} XP";
        QuestXpLabel = $"{Math.Min(TodayXp, safeGoal)}/{safeGoal} XP";
        QuestXpProgress = DailyGoalProgress;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        IsLoadError = false;
        ErrorMessage = null;

        try
        {
            await _learningRepository.EnsureSeededAsync();
            var courses = await _learningRepository.GetCoursesAsync();
            var stats = await _learningRepository.GetProfileStatsAsync();

            TotalXp = stats.TotalXp;
            TodayXp = stats.TodayXp;
            DailyGoalXp = Math.Max(1, stats.DailyGoalXp);
            CurrentStreak = stats.CurrentStreak;
            DailyGoalProgress = Math.Clamp((double)TodayXp / DailyGoalXp, 0.0, 1.0);
            DailyGoalHeaderText = $"Mục tiêu ngày: {TodayXp}/{DailyGoalXp} XP";

            QuestXpTitle = $"Kiếm {DailyGoalXp} XP";
            QuestXpLabel = $"{Math.Min(TodayXp, DailyGoalXp)}/{DailyGoalXp} XP";
            QuestXpProgress = DailyGoalProgress;

            bool isNetworkOffline = Connectivity.Current.NetworkAccess != NetworkAccess.Internet;
            IsOfflineBannerVisible = isNetworkOffline;

            if (IsSyncingContent)
            {
                SyncBadgeText = "• Đang đồng bộ";
                SyncBadgeTone = ComponentTone.Accent;
            }
            else if (isNetworkOffline || stats.UnsyncedAttemptsCount > 0)
            {
                SyncBadgeText = "• Chờ đồng bộ";
                SyncBadgeTone = ComponentTone.Warning;
            }
            else
            {
                SyncBadgeText = "Đã đồng bộ";
                SyncBadgeTone = ComponentTone.Success;
            }

            Units.Clear();
            if (courses.Count == 0)
            {
                IsEmpty = true;
                return;
            }

            IsEmpty = false;
            var activeCourse = courses[0];
            _activeCourseId = activeCourse.Id;
            CourseTitle = "Tiếng Anh";
            CourseFullTitle = activeCourse.Title;
            CourseLevel = activeCourse.Level;

            var detail = await _learningRepository.GetCourseDetailAsync(activeCourse.Id);
            if (detail is null)
            {
                IsLoadError = true;
                return;
            }

            int completedCount = detail.Units.SelectMany(u => u.Lessons).Count(l => l.IsCompleted);
            int questLessonsDone = Math.Min(completedCount, 2);
            QuestLessonsLabel = $"{questLessonsDone}/2";
            QuestLessonsProgress = Math.Clamp(questLessonsDone / 2.0, 0.0, 1.0);

            Guid? currentLessonId = detail.Units
                .SelectMany(u => u.Lessons)
                .FirstOrDefault(l => l.IsUnlocked && !l.IsCompleted)?.Id;

            int unitIndex = 0;
            foreach (var unit in detail.Units)
            {
                unitIndex++;
                int done = unit.Lessons.Count(l => l.IsCompleted);
                int totalInUnit = unit.Lessons.Count;

                var lessonNodes = new List<LessonNodeViewModel>(totalInUnit);
                for (int i = 0; i < totalInUnit; i++)
                {
                    var l = unit.Lessons[i];
                    bool isCurrent = currentLessonId.HasValue && l.Id == currentLessonId.Value;

                    Thickness margin = (i % 4) switch
                    {
                        0 => new Thickness(0, 0, 0, 0),
                        1 => new Thickness(0, 0, 88, 0),
                        2 => new Thickness(0, 0, 0, 0),
                        _ => new Thickness(88, 0, 0, 0)
                    };

                    lessonNodes.Add(new LessonNodeViewModel
                    {
                        LessonId = l.Id,
                        SortOrder = l.SortOrder,
                        UnitNumber = unitIndex,
                        LessonIndexInUnit = i + 1,
                        TotalLessonsInUnit = totalInUnit,
                        Title = l.Title,
                        Description = l.Description,
                        XpReward = l.XpReward,
                        ExerciseCount = l.ExerciseCount,
                        IsCompleted = l.IsCompleted,
                        IsUnlocked = l.IsUnlocked,
                        IsCurrent = isCurrent,
                        BestScorePercent = l.BestScorePercent,
                        PathMargin = margin,
                        ShowMascotBeside = unitIndex == 1 && (isCurrent || (currentLessonId is null && i == 1))
                    });
                }

                Units.Add(new UnitRoadmapViewModel
                {
                    UnitId = unit.Id,
                    UnitNumber = unitIndex,
                    Title = unit.Title,
                    Description = unit.Description,
                    ProgressLabel = $"{done}/{totalInUnit} bài",
                    Lessons = lessonNodes
                });
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải lộ trình học: {ex.Message}";
            IsLoadError = Units.Count == 0;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void OpenGoalSheet() => IsGoalSheetOpen = true;

    [RelayCommand]
    private void CloseGoalSheet() => IsGoalSheetOpen = false;

    [RelayCommand]
    private async Task SelectDailyGoalAsync(string? goalText)
    {
        if (!int.TryParse(goalText, out int goal)) return;
        DailyGoalXp = goal;
        IsGoalSheetOpen = false;

        await _learningRepository.UpdatePreferencesLocallyAsync(goal, "Asia/Ho_Chi_Minh");
        try
        {
            await _apiClient.UpdateLearningPreferencesAsync(
                new UpdateLearningPreferencesRequest(goal, "Asia/Ho_Chi_Minh"));
        }
        catch
        {
            // Bỏ qua nếu đang offline
        }
    }

    [RelayCommand]
    private void OpenLesson(LessonNodeViewModel? node)
    {
        if (node is null) return;
        SelectedLesson = node;

        if (!node.IsUnlocked)
        {
            IsLockedSheetOpen = true;
            return;
        }

        IsLessonSheetOpen = true;
    }

    [RelayCommand]
    private void CloseLessonSheet() => IsLessonSheetOpen = false;

    [RelayCommand]
    private void CloseLockedSheet() => IsLockedSheetOpen = false;

    [RelayCommand]
    private async Task StartSelectedLessonAsync()
    {
        var lesson = SelectedLesson;
        IsLessonSheetOpen = false;
        if (lesson is null) return;

        await Shell.Current.GoToAsync($"lessonplayer?lessonId={lesson.LessonId}");
    }

    [RelayCommand]
    private void OpenGuideSheet(UnitRoadmapViewModel? unit)
    {
        if (unit is null) return;
        SelectedGuideUnit = unit;
        IsGuideSheetOpen = true;
    }

    [RelayCommand]
    private void CloseGuideSheet() => IsGuideSheetOpen = false;

    [RelayCommand]
    private async Task OpenPlacementTestAsync()
    {
        await Shell.Current.GoToAsync("placement");
    }

    [RelayCommand]
    private async Task SyncAndRefreshContentAsync()
    {
        if (IsSyncingContent) return;
        IsSyncingContent = true;
        SyncBadgeText = "• Đang đồng bộ";
        SyncBadgeTone = ComponentTone.Accent;
        ErrorMessage = null;

        try
        {
            var syncSummary = await _syncService.SyncNowAsync();

            if (_activeCourseId != Guid.Empty)
            {
                var etag = await _learningRepository.GetCourseETagAsync(_activeCourseId);
                var bundleResult = await _apiClient.GetCourseBundleAsync(_activeCourseId, etag);
                if (bundleResult.IsSuccess && bundleResult.Value is not null)
                {
                    await _learningRepository.SaveCourseBundleAsync(bundleResult.Value);
                }
            }

            if (!syncSummary.IsSuccess)
            {
                IsOfflineBannerVisible = true;
                SyncBadgeText = "• Chờ đồng bộ";
                SyncBadgeTone = ComponentTone.Warning;
            }
            else
            {
                IsOfflineBannerVisible = false;
                SyncBadgeText = "Đã đồng bộ";
                SyncBadgeTone = ComponentTone.Success;
            }
        }
        catch
        {
            IsOfflineBannerVisible = true;
            SyncBadgeText = "• Chờ đồng bộ";
            SyncBadgeTone = ComponentTone.Warning;
        }
        finally
        {
            IsSyncingContent = false;
            await LoadAsync();
        }
    }
}
