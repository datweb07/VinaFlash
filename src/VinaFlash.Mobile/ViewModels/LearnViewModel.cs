using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed partial class StageRoadmapViewModel : ObservableObject
{
    public int StageNumber { get; init; }
    public string Title { get; init; } = string.Empty;
    public string RangeLabel { get; init; } = string.Empty;
    public string Subtitle { get; init; } = string.Empty;
    public List<UnitRoadmapViewModel> Units { get; init; } = new();

    [ObservableProperty]
    private bool _isSelected;

    public Color PillBackground => IsSelected
        ? ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF"))
        : ThemeTokenHelper.GetColor("SurfaceElevatedLight", "SurfaceElevatedDark", Color.FromArgb("#F7F7F7"));

    public Color PillBorder => IsSelected
        ? ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6"))
        : ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"));

    public Color TitleColor => IsSelected
        ? ThemeTokenHelper.GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D"))
        : ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B"));

    partial void OnIsSelectedChanged(bool value)
    {
        OnPropertyChanged(nameof(PillBackground));
        OnPropertyChanged(nameof(PillBorder));
        OnPropertyChanged(nameof(TitleColor));
    }
}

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

    // Chữ và icon trên nền xanh lá / xanh lam là màu trắng (#FFFFFF)
    public Color NodeIconColor => IsUnlocked
        ? Colors.White
        : Color.FromArgb("#636363");

    public Color NodeRingColor => IsCurrent
        ? Color.FromArgb("#58CC02")
        : Colors.Transparent;
}

public sealed partial class LearnViewModel : BaseViewModel
{
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly IApiClient _apiClient;
    private readonly ISyncService _syncService;
    private readonly IAutoSyncCoordinator _autoSync;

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
    private int _coins;

    [ObservableProperty]
    private int _gems;

    [ObservableProperty]
    private double _dailyGoalProgress;

    [ObservableProperty]
    private string _dailyGoalHeaderText = "Mục tiêu ngày: 0/30 XP";

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private bool _isLoadError;

    [ObservableProperty]
    private StageRoadmapViewModel? _selectedStage;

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

    public ObservableCollection<StageRoadmapViewModel> Stages { get; } = new();
    public ObservableCollection<UnitRoadmapViewModel> DisplayedUnits { get; } = new();

    public LearnViewModel(
        ILocalLearningRepository learningRepository,
        ILocalWalletRepository walletRepository,
        IApiClient apiClient,
        ISyncService syncService,
        IAutoSyncCoordinator autoSync)
    {
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _apiClient = apiClient;
        _syncService = syncService;
        _autoSync = autoSync;
        _walletRepository.WalletChanged += (_, w) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                Coins = w.Coins;
                Gems = w.Gems;
            });
        };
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
            var wallet = await _walletRepository.GetCachedWalletAsync();
            Coins = wallet.Coins;
            Gems = wallet.Gems;

            TotalXp = stats.TotalXp;
            TodayXp = stats.TodayXp;
            DailyGoalXp = Math.Max(1, stats.DailyGoalXp);
            CurrentStreak = stats.CurrentStreak;
            DailyGoalProgress = Math.Clamp((double)TodayXp / DailyGoalXp, 0.0, 1.0);
            DailyGoalHeaderText = $"Mục tiêu ngày: {TodayXp}/{DailyGoalXp} XP";

            QuestXpTitle = $"Kiếm {DailyGoalXp} XP";
            QuestXpLabel = $"{Math.Min(TodayXp, DailyGoalXp)}/{DailyGoalXp} XP";
            QuestXpProgress = DailyGoalProgress;

            int previousStageNumber = SelectedStage?.StageNumber ?? 1;
            Stages.Clear();
            DisplayedUnits.Clear();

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

            var allUnits = new List<UnitRoadmapViewModel>();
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
                        ShowMascotBeside = (i == 0 && unitIndex % 2 == 1) || isCurrent
                    });
                }

                allUnits.Add(new UnitRoadmapViewModel
                {
                    UnitId = unit.Id,
                    UnitNumber = unitIndex,
                    Title = unit.Title,
                    Description = unit.Description,
                    ProgressLabel = $"{done}/{totalInUnit} bài",
                    Lessons = lessonNodes
                });
            }

            // Chia lộ trình thành 3 Giai đoạn giống Duolingo (0-50, 50-100, 100-150)
            var stageDefs = new (int Num, string Title, string Range, string Sub, int StartIdx, int Count)[]
            {
                (1, "Giai đoạn 1", "0 - 50", "Nền tảng giao tiếp", 0, 3),
                (2, "Giai đoạn 2", "50 - 100", "Giao tiếp thực tế", 3, 3),
                (3, "Giai đoạn 3", "100 - 150", "Tự tin hội thoại", 6, Math.Max(0, allUnits.Count - 6))
            };

            foreach (var def in stageDefs)
            {
                var slice = allUnits.Skip(def.StartIdx).Take(def.Count).ToList();
                if (slice.Count == 0) continue;

                Stages.Add(new StageRoadmapViewModel
                {
                    StageNumber = def.Num,
                    Title = def.Title,
                    RangeLabel = def.Range,
                    Subtitle = def.Sub,
                    Units = slice
                });
            }

            var targetStage = Stages.FirstOrDefault(s => s.StageNumber == previousStageNumber) ?? Stages.FirstOrDefault();
            if (targetStage is not null)
            {
                SelectStage(targetStage);
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải lộ trình học: {ex.Message}";
            IsLoadError = Stages.Count == 0;
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private void SelectStage(StageRoadmapViewModel? stage)
    {
        if (stage is null) return;

        foreach (var s in Stages)
        {
            s.IsSelected = s == stage;
        }

        SelectedStage = stage;
        DisplayedUnits.Clear();
        foreach (var u in stage.Units)
        {
            DisplayedUnits.Add(u);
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
        _autoSync.ScheduleSync();
        try
        {
            await _apiClient.UpdateLearningPreferencesAsync(
                new UpdateLearningPreferencesRequest(goal, "Asia/Ho_Chi_Minh"));
        }
        catch
        {
            // Bỏ qua nếu không có mạng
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
}
