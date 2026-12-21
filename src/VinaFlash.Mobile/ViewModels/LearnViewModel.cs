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
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public string ProgressLabel { get; init; } = string.Empty;
    public List<LessonNodeViewModel> Lessons { get; init; } = new();
}

public sealed class LessonNodeViewModel
{
    public Guid LessonId { get; init; }
    public int SortOrder { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Description { get; init; }
    public int XpReward { get; init; }
    public int ExerciseCount { get; init; }
    public bool IsCompleted { get; init; }
    public bool IsUnlocked { get; init; }
    public int BestScorePercent { get; init; }

    public string LeadingBadge => IsCompleted ? "✓" : SortOrder.ToString();
    public string StatusText => IsCompleted ? "Xong" : (IsUnlocked ? "Học" : "Khóa");
    public ComponentTone StatusTone => IsCompleted ? ComponentTone.Success : (IsUnlocked ? ComponentTone.Accent : ComponentTone.Neutral);
    public string MetaText => IsCompleted
        ? $"{ExerciseCount} câu • Tốt nhất {BestScorePercent}% • +{XpReward} XP"
        : $"{ExerciseCount} câu • +{XpReward} XP";
    public double NodeOpacity => IsUnlocked ? 1.0 : 0.5;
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
    private string _courseTitle = "Tiếng Anh cơ bản cho người Việt";

    [ObservableProperty]
    private string _courseLevel = "A1 - Cơ bản";

    [ObservableProperty]
    private int _totalXp;

    [ObservableProperty]
    private int _todayXp;

    [ObservableProperty]
    private int _dailyGoalXp = 20;

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private double _dailyGoalProgress;

    [ObservableProperty]
    private string _dailyGoalLabel = "0 / 20 XP";

    [ObservableProperty]
    private string _syncBadgeText = "Sẵn sàng học offline";

    [ObservableProperty]
    private ComponentTone _syncBadgeTone = ComponentTone.Success;

    [ObservableProperty]
    private bool _isSyncingContent;

    [ObservableProperty]
    private bool _isEmpty;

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

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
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
            DailyGoalLabel = $"{TodayXp} / {DailyGoalXp} XP";

            if (stats.UnsyncedAttemptsCount > 0)
            {
                SyncBadgeText = $"{stats.UnsyncedAttemptsCount} bài chờ đồng bộ";
                SyncBadgeTone = ComponentTone.Warning;
            }
            else
            {
                SyncBadgeText = "Đã lưu offline";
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
            CourseTitle = activeCourse.Title;
            CourseLevel = activeCourse.Level;

            var detail = await _learningRepository.GetCourseDetailAsync(activeCourse.Id);
            if (detail is null) return;

            foreach (var unit in detail.Units)
            {
                int done = unit.Lessons.Count(l => l.IsCompleted);
                Units.Add(new UnitRoadmapViewModel
                {
                    UnitId = unit.Id,
                    Title = unit.Title,
                    Description = unit.Description,
                    ProgressLabel = $"{done}/{unit.Lessons.Count} bài",
                    Lessons = unit.Lessons.Select(l => new LessonNodeViewModel
                    {
                        LessonId = l.Id,
                        SortOrder = l.SortOrder,
                        Title = l.Title,
                        Description = l.Description,
                        XpReward = l.XpReward,
                        ExerciseCount = l.ExerciseCount,
                        IsCompleted = l.IsCompleted,
                        IsUnlocked = l.IsUnlocked,
                        BestScorePercent = l.BestScorePercent
                    }).ToList()
                });
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải lộ trình học: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task OpenLessonAsync(LessonNodeViewModel? node)
    {
        if (node is null) return;

        if (!node.IsUnlocked)
        {
            await Shell.Current.DisplayAlertAsync(
                "Bài học chưa mở khóa",
                "Hãy hoàn thành bài học liền trước để mở khóa bài này.",
                "Đã hiểu");
            return;
        }

        await Shell.Current.GoToAsync($"lessonplayer?lessonId={node.LessonId}");
    }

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
        ErrorMessage = null;

        try
        {
            // 1. Đồng bộ tiến độ học & flashcard hai chiều (nếu đã đăng nhập)
            var syncSummary = await _syncService.SyncNowAsync();

            // 2. Cập nhật gói nội dung khóa học mới nhất theo ETag (nếu có mạng & đăng nhập)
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
                // Vẫn hoạt động bình thường ở chế độ offline
                SyncBadgeText = "Chế độ offline";
                SyncBadgeTone = ComponentTone.Neutral;
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Đồng bộ chưa hoàn tất (bạn vẫn học offline bình thường): {ex.Message}";
        }
        finally
        {
            IsSyncingContent = false;
            await LoadAsync();
        }
    }
}
