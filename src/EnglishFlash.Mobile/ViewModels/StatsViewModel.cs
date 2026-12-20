using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Enums;
using EnglishFlash.Mobile.Controls;

namespace EnglishFlash.Mobile.ViewModels;

public partial class StatsViewModel : BaseViewModel
{
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IReviewLogRepository _reviewLogRepository;
    private readonly IReviewQueueService _reviewQueueService;
    private readonly IDateTimeProvider _clock;

    public WeeklyActivityChartDrawable ChartDrawable { get; } = new();
    public event Action? ChartDataUpdated;

    [ObservableProperty]
    private bool _isRefreshing;

    [ObservableProperty]
    private int _reviewedTodayCount;

    [ObservableProperty]
    private int _currentStreakDays;

    [ObservableProperty]
    private double _retentionRatePercent;

    [ObservableProperty]
    private int _totalReviews;

    [ObservableProperty]
    private string _streakMessage = "Bắt đầu ôn tập hôm nay để tạo chuỗi streak!";

    // Phân bố 4 mức đánh giá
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

    // Tổng quan mức độ thuộc thẻ trên toàn bộ các bộ thẻ
    [ObservableProperty]
    private int _masteredCardsCount;

    [ObservableProperty]
    private int _learningCardsCount;

    [ObservableProperty]
    private int _newCardsCount;

    [ObservableProperty]
    private int _totalCardsCount;

    public StatsViewModel(
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IReviewLogRepository reviewLogRepository,
        IReviewQueueService reviewQueueService,
        IDateTimeProvider clock)
    {
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _reviewLogRepository = reviewLogRepository;
        _reviewQueueService = reviewQueueService;
        _clock = clock;
        Title = "Thống kê";
    }

    [RelayCommand]
    public async Task LoadStatsAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var now = _clock.UtcNow;
            var logs = await _reviewLogRepository.GetAllAsync();

            var stats = _reviewQueueService.CalculateStats(logs, now);
            ReviewedTodayCount = stats.ReviewedTodayCount;
            CurrentStreakDays = stats.CurrentStreakDays;
            RetentionRatePercent = stats.RetentionRatePercent;
            TotalReviews = stats.TotalReviews;

            StreakMessage = stats.CurrentStreakDays switch
            {
                0 => "Hãy ôn tập hôm nay để bắt đầu chuỗi streak!",
                1 => "Khởi đầu tuyệt vời! Duy trì đều đặn mỗi ngày nhé.",
                < 7 => $"Đang giữ phong độ {stats.CurrentStreakDays} ngày liên tiếp!",
                _ => $"Xuất sắc! Chuỗi {stats.CurrentStreakDays} ngày liên tiếp không gián đoạn."
            };

            // Biểu đồ 7 ngày gần nhất
            IReadOnlyList<DailyActivityDto> last7Days = _reviewQueueService.BuildDailyActivity(logs, 7, now);
            ChartDrawable.Data = last7Days;
            ChartDrawable.IsDarkTheme =
                Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;

            // Phân bố 4 mức đánh giá
            AgainCount = logs.Count(l => l.Rating == ReviewRating.Again);
            HardCount = logs.Count(l => l.Rating == ReviewRating.Hard);
            GoodCount = logs.Count(l => l.Rating == ReviewRating.Good);
            EasyCount = logs.Count(l => l.Rating == ReviewRating.Easy);

            double total = Math.Max(1, logs.Count);
            AgainRatio = AgainCount / total;
            HardRatio = HardCount / total;
            GoodRatio = GoodCount / total;
            EasyRatio = EasyCount / total;

            // Thống kê độ thuộc của tất cả thẻ
            var decks = await _deckRepository.GetAllAsync();
            int mastered = 0, learning = 0, fresh = 0;
            foreach (var deck in decks)
            {
                var cards = await _cardRepository.GetByDeckIdAsync(deck.Id);
                foreach (var card in cards)
                {
                    if (card.IsNew)
                    {
                        fresh++;
                    }
                    else if (card.IntervalDays >= 7)
                    {
                        mastered++;
                    }
                    else
                    {
                        learning++;
                    }
                }
            }

            MasteredCardsCount = mastered;
            LearningCardsCount = learning;
            NewCardsCount = fresh;
            TotalCardsCount = mastered + learning + fresh;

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

    public void RefreshTheme()
    {
        ChartDrawable.IsDarkTheme =
            Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        ChartDataUpdated?.Invoke();
    }
}
