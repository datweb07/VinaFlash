using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Controls;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class DailyQuestItemViewModel
{
    public string Title { get; init; } = string.Empty;
    public string ProgressText { get; init; } = string.Empty;
    public double Ratio { get; init; }
    public bool IsCompleted { get; init; }
    public ComponentTone Tone => IsCompleted ? ComponentTone.Success : ComponentTone.Accent;
    public string BadgeText => IsCompleted ? "Hoàn thành" : "Đang làm";
}

public sealed class AchievementItemViewModel
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string ProgressText { get; init; } = string.Empty;
    public bool IsUnlocked { get; init; }
    public ComponentTone Tone => IsUnlocked ? ComponentTone.Success : ComponentTone.Neutral;
    public string StatusText => IsUnlocked ? "Đã đạt" : "Chưa đạt";
}

public sealed class LeaderboardItemViewModel
{
    public int Rank { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public int WeeklyXp { get; init; }
    public int CurrentStreak { get; init; }
    public bool IsCurrentUser { get; init; }
    public string RankText => $"#{Rank}";
    public string SubText => $"Streak {CurrentStreak} ngày";
    public ComponentTone XpTone => IsCurrentUser ? ComponentTone.Accent : ComponentTone.Neutral;
}

public partial class StatsViewModel : BaseViewModel
{
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IReviewLogRepository _reviewLogRepository;
    private readonly IReviewQueueService _reviewQueueService;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly IApiClient _apiClient;
    private readonly IAppPreferencesService _appPreferences;
    private readonly IDateTimeProvider _clock;

    public WeeklyActivityChartDrawable ChartDrawable { get; } = new();
    public event Action? ChartDataUpdated;

    public ObservableCollection<DailyQuestItemViewModel> DailyQuests { get; } = new();
    public ObservableCollection<AchievementItemViewModel> Achievements { get; } = new();
    public ObservableCollection<LeaderboardItemViewModel> LeaderboardEntries { get; } = new();

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private int _reviewedTodayCount;

    [ObservableProperty]
    private int _currentStreakDays;

    [ObservableProperty]
    private int _totalXp;

    [ObservableProperty]
    private int _heartsCount = 5;

    [ObservableProperty]
    private string _featuredAchievementTitle = "Một tuần chăm chỉ";

    [ObservableProperty]
    private string _featuredAchievementDescription = "Duy trì thói quen học mỗi ngày để mở khóa huy hiệu đầu tiên!";

    [ObservableProperty]
    private double _retentionRatePercent;

    [ObservableProperty]
    private int _totalReviews;

    [ObservableProperty]
    private string _streakMessage = "Bắt đầu học hôm nay để tạo chuỗi streak!";

    [ObservableProperty]
    private int _againCount;

    [ObservableProperty]
    private int _hardCount;

    [ObservableProperty]
    private int _goodCount;

    [ObservableProperty]
    private int _easyCount;

    [ObservableProperty]
    private double _againRatio;

    [ObservableProperty]
    private double _hardRatio;

    [ObservableProperty]
    private double _goodRatio;

    [ObservableProperty]
    private double _easyRatio;

    [ObservableProperty]
    private int _masteredCardsCount;

    [ObservableProperty]
    private int _learningCardsCount;

    [ObservableProperty]
    private int _newCardsCount;

    [ObservableProperty]
    private int _totalCardsCount;

    [ObservableProperty]
    private string _leaderboardNote = "Đăng nhập và kết nối mạng để xem bảng xếp hạng tuần (Top 20).";

    [ObservableProperty]
    private bool _hasLeaderboard;

    public StatsViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IReviewLogRepository reviewLogRepository,
        IReviewQueueService reviewQueueService,
        ILocalLearningRepository learningRepository,
        IApiClient apiClient,
        IAppPreferencesService appPreferences,
        IDateTimeProvider clock)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _reviewLogRepository = reviewLogRepository;
        _reviewQueueService = reviewQueueService;
        _learningRepository = learningRepository;
        _apiClient = apiClient;
        _appPreferences = appPreferences;
        _clock = clock;
        Title = "Thành tích";
    }

    [RelayCommand]
    public async Task LoadStatsAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var now = _clock.UtcNow;
            var logs = await _reviewLogRepository.GetAllAsync();
            var localLearningStats = await _learningRepository.GetProfileStatsAsync();

            var stats = _reviewQueueService.CalculateStats(logs, now);
            ReviewedTodayCount = stats.ReviewedTodayCount;
            CurrentStreakDays = Math.Max(stats.CurrentStreakDays, localLearningStats.CurrentStreak);
            RetentionRatePercent = stats.RetentionRatePercent;
            TotalReviews = stats.TotalReviews;

            StreakMessage = CurrentStreakDays switch
            {
                0 => "Hãy hoàn thành 1 bài học hoặc ôn thẻ hôm nay để bắt đầu chuỗi streak!",
                1 => "Khởi đầu thuận lợi! Duy trì đều đặn mỗi ngày nhé.",
                < 7 => $"Đang giữ phong độ {CurrentStreakDays} ngày liên tiếp!",
                _ => $"Xuất sắc! Chuỗi {CurrentStreakDays} ngày liên tiếp không gián đoạn."
            };

            // Biểu đồ 7 ngày gần nhất
            IReadOnlyList<DailyActivityDto> last7Days = _reviewQueueService.BuildDailyActivity(logs, 7, now);
            ChartDrawable.Data = last7Days;
            ChartDrawable.IsDarkTheme =
                Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;

            AgainCount = logs.Count(l => l.Rating == ReviewRating.Again);
            HardCount = logs.Count(l => l.Rating == ReviewRating.Hard);
            GoodCount = logs.Count(l => l.Rating == ReviewRating.Good);
            EasyCount = logs.Count(l => l.Rating == ReviewRating.Easy);

            double total = Math.Max(1, logs.Count);
            AgainRatio = AgainCount / total;
            HardRatio = HardCount / total;
            GoodRatio = GoodCount / total;
            EasyRatio = EasyCount / total;

            var decks = await _deckRepository.GetAllAsync();
            int mastered = 0, learning = 0, fresh = 0;
            foreach (var deck in decks)
            {
                var cards = await _cardRepository.GetByDeckIdAsync(deck.Id);
                foreach (var card in cards)
                {
                    if (card.IsNew) fresh++;
                    else if (card.IntervalDays >= 7) mastered++;
                    else learning++;
                }
            }

            MasteredCardsCount = mastered;
            LearningCardsCount = learning;
            NewCardsCount = fresh;
            TotalCardsCount = mastered + learning + fresh;

            TotalXp = localLearningStats.TotalXp;

            // Mặc định offline cho Nhiệm vụ ngày & Huy hiệu cơ bản
            PopulateLocalGamification(localLearningStats, ReviewedTodayCount);

            // Best-effort cập nhật từ Backend (Nhiệm vụ, Feature Flag Hearts, Huy hiệu & Top 20 tuần)
            await TryLoadOnlineGamificationAsync();

            var featured = Achievements.FirstOrDefault(a => a.IsUnlocked) ?? Achievements.FirstOrDefault();
            if (featured is not null)
            {
                FeaturedAchievementTitle = featured.Title;
                FeaturedAchievementDescription = featured.Description;
            }
            else if (CurrentStreakDays > 0)
            {
                FeaturedAchievementTitle = "Một tuần chăm chỉ";
                FeaturedAchievementDescription = $"Bạn đã học {CurrentStreakDays} ngày liên tiếp. Giữ vững phong độ nhé!";
            }

            ChartDataUpdated?.Invoke();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải thống kê: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task GoToLearnAsync()
    {
        await Shell.Current.GoToAsync("//learn");
    }

    [RelayCommand]
    private async Task OpenLeaderboardAsync()
    {
        await Shell.Current.GoToAsync("leaderboard");
    }

    private void PopulateLocalGamification(LocalProfileStatsDto local, int reviewsToday)
    {
        DailyQuests.Clear();
        int goal = Math.Max(1, local.DailyGoalXp);
        DailyQuests.Add(new DailyQuestItemViewModel
        {
            Title = $"Đạt mục tiêu {goal} XP hôm nay",
            ProgressText = $"{local.TodayXp} / {goal} XP",
            Ratio = Math.Clamp((double)local.TodayXp / goal, 0, 1),
            IsCompleted = local.TodayXp >= goal
        });
        DailyQuests.Add(new DailyQuestItemViewModel
        {
            Title = "Ôn tập 5 thẻ từ vựng",
            ProgressText = $"{Math.Min(reviewsToday, 5)} / 5 thẻ",
            Ratio = Math.Clamp(reviewsToday / 5.0, 0, 1),
            IsCompleted = reviewsToday >= 5
        });

        Achievements.Clear();
        Achievements.Add(new AchievementItemViewModel
        {
            Title = "Tích lũy 100 XP",
            Description = "Đạt tổng cộng 100 XP từ các bài học.",
            ProgressText = $"{Math.Min(local.TotalXp, 100)} / 100",
            IsUnlocked = local.TotalXp >= 100
        });
        Achievements.Add(new AchievementItemViewModel
        {
            Title = "Chuỗi 3 ngày",
            Description = "Duy trì chuỗi học 3 ngày liên tiếp.",
            ProgressText = $"{Math.Min(local.LongestStreak, 3)} / 3",
            IsUnlocked = local.LongestStreak >= 3
        });
    }

    private async Task TryLoadOnlineGamificationAsync()
    {
        try
        {
            var summaryRes = await _apiClient.GetProgressSummaryAsync();
            if (summaryRes.IsSuccess && summaryRes.Value is not null)
            {
                // Đồng bộ feature flag Hearts từ server (mặc định tắt)
                _appPreferences.HeartsEnabled = summaryRes.Value.HeartsEnabled;

                DailyQuests.Clear();
                foreach (var q in summaryRes.Value.DailyQuests)
                {
                    DailyQuests.Add(new DailyQuestItemViewModel
                    {
                        Title = q.Title,
                        ProgressText = $"{q.Current} / {q.Target}",
                        Ratio = q.Target > 0 ? Math.Clamp((double)q.Current / q.Target, 0, 1) : 0,
                        IsCompleted = q.IsCompleted
                    });
                }
            }

            var achRes = await _apiClient.GetAchievementsAsync();
            if (achRes.IsSuccess && achRes.Value is { Count: > 0 })
            {
                Achievements.Clear();
                foreach (var a in achRes.Value)
                {
                    Achievements.Add(new AchievementItemViewModel
                    {
                        Title = a.Title,
                        Description = a.Description,
                        ProgressText = $"{a.CurrentValue} / {a.Threshold}",
                        IsUnlocked = a.IsUnlocked
                    });
                }
            }

            var lbRes = await _apiClient.GetWeeklyLeaderboardAsync();
            if (lbRes.IsSuccess && lbRes.Value is not null)
            {
                LeaderboardEntries.Clear();
                foreach (var e in lbRes.Value.TopEntries)
                {
                    LeaderboardEntries.Add(new LeaderboardItemViewModel
                    {
                        Rank = e.Rank,
                        DisplayName = e.IsCurrentUser ? $"{e.DisplayName} (Bạn)" : e.DisplayName,
                        WeeklyXp = e.WeeklyXp,
                        CurrentStreak = e.CurrentStreak,
                        IsCurrentUser = e.IsCurrentUser
                    });
                }

                if (lbRes.Value.CurrentUserEntry is not null &&
                    !lbRes.Value.TopEntries.Any(e => e.IsCurrentUser))
                {
                    var me = lbRes.Value.CurrentUserEntry;
                    LeaderboardEntries.Add(new LeaderboardItemViewModel
                    {
                        Rank = me.Rank,
                        DisplayName = $"{me.DisplayName} (Bạn)",
                        WeeklyXp = me.WeeklyXp,
                        CurrentStreak = me.CurrentStreak,
                        IsCurrentUser = true
                    });
                }

                HasLeaderboard = LeaderboardEntries.Count > 0;
                LeaderboardNote = $"Tuần {lbRes.Value.WeekStartLocal:dd/MM} – {lbRes.Value.WeekEndLocal:dd/MM}";
            }
            else
            {
                HasLeaderboard = false;
                LeaderboardNote = "Đăng nhập ở tab Hồ sơ để tham gia bảng xếp hạng tuần (Top 20).";
            }
        }
        catch
        {
            HasLeaderboard = false;
        }
    }

    public void RefreshTheme()
    {
        ChartDrawable.IsDarkTheme =
            Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        ChartDataUpdated?.Invoke();
    }
}
