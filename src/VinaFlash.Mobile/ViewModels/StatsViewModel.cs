using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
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

public sealed class AchievementItemViewModel
{
    public string Title { get; init; } = string.Empty;
    public string Description { get; init; } = string.Empty;
    public string ProgressText { get; init; } = string.Empty;
    public bool IsUnlocked { get; init; }

    /// <summary>Đã đi được bao xa, từ 0 tới 1.</summary>
    public double Progress { get; init; }
    public ComponentTone Tone => IsUnlocked ? ComponentTone.Success : ComponentTone.Neutral;
    public string StatusText => IsUnlocked ? AppStrings.DaDat : AppStrings.ChuaDat;
}

public sealed class LeaderboardItemViewModel
{
    public int Rank { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public int WeeklyXp { get; init; }
    public int CurrentStreak { get; init; }
    public bool IsCurrentUser { get; init; }
    public string RankText => $"#{Rank}";
    public string SubText => string.Format(AppStrings.ChuoiNgayFormat, CurrentStreak);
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
    private string _featuredAchievementTitle = AppStrings.MotTuanChamChi;

    [ObservableProperty]
    private string _featuredAchievementDescription = AppStrings.DuyTriThoiQuenHocMoi;

    [ObservableProperty]
    private double _featuredProgress;

    [ObservableProperty]
    private string _featuredProgressText = string.Empty;

    [ObservableProperty]
    private double _retentionRatePercent;

    [ObservableProperty]
    private int _totalReviews;

    [ObservableProperty]
    private string _streakMessage = AppStrings.BatDauHocHomNayDe;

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
    private string _leaderboardNote = AppStrings.DangNhapVaKetNoiMang;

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
        Title = AppStrings.ThanhTich;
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
                0 => AppStrings.HayHoanThanh1BaiHoc,
                1 => AppStrings.KhoiDauThuanLoiDuyTri,
                < 7 => string.Format(AppStrings.DangGiuPhongDoNgayLienFormat, CurrentStreakDays),
                _ => string.Format(AppStrings.XuatSacChuoiNgayLienTiepFormat, CurrentStreakDays)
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
            PopulateLocalGamification(localLearningStats);

            // Best-effort cập nhật từ Backend (Nhiệm vụ, Feature Flag Hearts, Huy hiệu & Top 20 tuần)
            await TryLoadOnlineGamificationAsync();

            // Huy hiệu sắp đạt nhất; đạt hết rồi thì nêu cái đầu tiên
            var featured = Achievements.Where(a => !a.IsUnlocked).MaxBy(a => a.Progress) ?? Achievements.FirstOrDefault();
            if (featured is not null)
            {
                FeaturedAchievementTitle = featured.Title;
                FeaturedAchievementDescription = featured.Description;
                FeaturedProgress = featured.Progress;
                FeaturedProgressText = featured.ProgressText;
            }
            else if (CurrentStreakDays > 0)
            {
                FeaturedAchievementTitle = AppStrings.MotTuanChamChi;
                FeaturedAchievementDescription = string.Format(AppStrings.BanDaHocNgayLienTiepFormat, CurrentStreakDays);
            }

            ChartDataUpdated?.Invoke();
        }
        catch (Exception ex)
        {
            ErrorMessage = UserMessageMapper.FromException(ex, AppStrings.KhongTheTaiThongKeBan);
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
        await AppShell.Main.GoToAsync("//learn");
    }

    [RelayCommand]
    private async Task OpenQuestsAsync()
    {
        await AppShell.Main.GoToAsync("//quests");
    }

    [RelayCommand]
    private async Task OpenLeaderboardAsync()
    {
        await AppShell.Main.GoToAsync("//league");
    }

    private void PopulateLocalGamification(LocalProfileStatsDto local)
    {
        Achievements.Clear();
        Achievements.Add(new AchievementItemViewModel
        {
            Title = AppStrings.TichLuy100Xp,
            Description = AppStrings.DatTongCong100XpTu,
            ProgressText = $"{Math.Min(local.TotalXp, 100)} / 100",
            IsUnlocked = local.TotalXp >= 100,
            Progress = Math.Min(1, local.TotalXp / 100.0)
        });
        Achievements.Add(new AchievementItemViewModel
        {
            Title = AppStrings.Chuoi3Ngay,
            Description = AppStrings.DuyTriChuoiHoc3Ngay,
            ProgressText = $"{Math.Min(local.LongestStreak, 3)} / 3",
            IsUnlocked = local.LongestStreak >= 3,
            Progress = Math.Min(1, local.LongestStreak / 3.0)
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
                        IsUnlocked = a.IsUnlocked,
                        Progress = a.IsUnlocked ? 1 : Math.Clamp((double)a.CurrentValue / Math.Max(1, a.Threshold), 0, 1)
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
                        DisplayName = e.IsCurrentUser ? string.Format(AppStrings.BanFormat, e.DisplayName) : e.DisplayName,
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
                        DisplayName = string.Format(AppStrings.BanFormat, me.DisplayName),
                        WeeklyXp = me.WeeklyXp,
                        CurrentStreak = me.CurrentStreak,
                        IsCurrentUser = true
                    });
                }

                HasLeaderboard = LeaderboardEntries.Count > 0;
                LeaderboardNote = string.Format(AppStrings.TuanFormat, lbRes.Value.WeekStartLocal, lbRes.Value.WeekEndLocal);
            }
            else
            {
                HasLeaderboard = false;
                LeaderboardNote = AppStrings.DangNhapOTabHoSo2;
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
