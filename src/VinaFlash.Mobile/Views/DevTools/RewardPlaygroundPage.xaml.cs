using VinaFlash.Application.Rewards;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>
/// Màn hình "Phòng thử hiệu ứng" chỉ dành cho chế độ Debug để kiểm tra từng hiệu ứng,
/// đo FPS thực tế và kiểm chứng Reduce Motion / Sound / Haptic.
/// </summary>
public partial class RewardPlaygroundPage : ContentPage
{
    private readonly IRewardQueue _rewardQueue;
    private readonly IRewardCelebrationHost _rewardHost;
    private readonly IAppPreferencesService _preferences;

    public RewardPlaygroundPage(
        IRewardQueue rewardQueue,
        IRewardCelebrationHost rewardHost,
        IAppPreferencesService preferences)
    {
        InitializeComponent();

        _rewardQueue = rewardQueue;
        _rewardHost = rewardHost;
        _preferences = preferences;

        SoundToggle.IsToggled = _preferences.SoundEnabled;
        HapticToggle.IsToggled = _preferences.HapticEnabled;
        ReduceMotionToggle.IsToggled = _preferences.ReduceMotionEnabled;

        SoundToggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(SoundToggle.IsToggled))
                _preferences.SoundEnabled = SoundToggle.IsToggled;
        };
        HapticToggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(HapticToggle.IsToggled))
                _preferences.HapticEnabled = HapticToggle.IsToggled;
        };
        ReduceMotionToggle.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(ReduceMotionToggle.IsToggled))
                _preferences.ReduceMotionEnabled = ReduceMotionToggle.IsToggled;
        };

        BackButton.Command = new Command(async () => await Shell.Current.GoToAsync(".."));
        FullComboButton.Command = new Command(async () => await RunFullComboAsync());
        BtnLesson.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.LessonCompleted("Bài 1: Chào hỏi", 100, 24)));
        BtnXp.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.XpGained(25)));
        BtnProvisionalXp.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.XpGained(15, isProvisional: true)));
        BtnDailyGoal.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.DailyGoalReached(20)));
        BtnStreak.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.StreakMilestone(7)));
        BtnBadge.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.BadgeUnlocked("PERFECT_5", "Chuỗi hoàn hảo", "Đạt 100% ở 5 bài học liên tiếp")));
        BtnGift.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.GiftReceived("Quà chào mừng VinaFlash", "Chạm vào hộp quà hoặc bấm Mở quà!", "welcome_gift", 1)));
        BtnItem.Command = new Command(async () => await EnqueueAndRefreshAsync(RewardEvent.ItemReceived("streak_freeze", "Khiên bảo vệ chuỗi", 1)));
        BtnLeague.Command = new Command(async () => await EnqueueAndRefreshAsync(new RewardEvent
        {
            Type = RewardEventType.LeagueChanged,
            Title = "Thăng hạng Bạc!",
            Subtitle = "Bạn nằm trong Top 10 giải đấu tuần này",
            BadgeOrItemCode = "LEAGUE_SILVER"
        }));
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
#if !DEBUG && !VF_LAB
        _ = Shell.Current.GoToAsync("..");
        return;
#else
        RefreshTelemetry();
#endif
    }

    private void RefreshTelemetry()
    {
        double fps = _rewardHost.LastMeasuredFps;
        FpsLabel.Text = fps > 0
            ? $"FPS gần nhất: {fps:0.0} fps (mục tiêu ~60fps)"
            : "FPS gần nhất: Chưa đo (hãy chạy 1 hiệu ứng khi tắt Reduce Motion)";
        StatusLabel.Text = $"Đang chờ trong hàng đợi: {_rewardQueue.PendingCount} sự kiện";
    }

    private async Task EnqueueAndRefreshAsync(RewardEvent rewardEvent)
    {
        await _rewardQueue.EnqueueAsync(rewardEvent);
        RefreshTelemetry();
    }

    private async Task RunFullComboAsync()
    {
        // Nạp đảo ngược thứ tự + 2 sự kiện XP để kiểm chứng ưu tiên và gộp thành +40 XP
        await _rewardQueue.EnqueueRangeAsync([
            RewardEvent.BadgeUnlocked("DEBUG_FIRST_STAR", "Ngôi sao tiên phong", "Hoàn thành chuỗi thử nghiệm đầu tiên"),
            RewardEvent.StreakMilestone(7),
            RewardEvent.DailyGoalReached(20),
            RewardEvent.XpGained(24),
            RewardEvent.XpGained(16),
            RewardEvent.LessonCompleted("Chào hỏi & Giao tiếp cơ bản", 100, 40)
        ]);
        RefreshTelemetry();
    }
}
