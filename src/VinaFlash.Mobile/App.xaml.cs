using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly AppShell _shell;
    private readonly IAutoSyncCoordinator _autoSync;
    private readonly IRewardCelebrationHost _rewardHost;

    public App(
        AppShell shell,
        IAutoSyncCoordinator autoSync,
        IRewardCelebrationHost rewardHost,
        IAppPreferencesService preferences)
    {
        InitializeComponent();
        DesignTheme.Initialize(this, preferences.HighContrastEnabled);
        if (preferences.DarkModeOverride is { } dark) UserAppTheme = dark ? AppTheme.Dark : AppTheme.Light;
        _shell = shell;
        _autoSync = autoSync;
        _rewardHost = rewardHost;

        // Người đã bật nhắc học từ bản cũ (chưa hề được hẹn) được hẹn ngay ở lần mở này
#if ANDROID
        Platforms.Android.AndroidReminders.CreateChannels();
        var gate = IPlatformApplication.Current!.Services.GetRequiredService<Services.Learner.LearnerGate>();
        gate.Changed += (_, _) => Platforms.Android.CaptureActivity.Follow(gate);
#endif
        Reminders.SetDaily(preferences.DailyReminderEnabled, preferences.DailyReminderTime);
        PushRegistration.Sync();
    }

    /// <summary>Mở trang Thêm bạn với mã đã điền sẵn. Lúc khởi động nguội phải đợi Shell dựng xong.</summary>
    public static void OpenInvite(string code) => OpenRoute($"friends?code={Uri.EscapeDataString(code)}");

    public static void OpenRoute(string route) => Safely.Run(() => MainThread.InvokeOnMainThreadAsync(() => OpenRouteAsync(route)));

    /// <summary>Mở trang theo lệnh từ ngoài app: thông báo, link mời, app ngân hàng gọi về.</summary>
    public static async Task OpenRouteAsync(string route)
    {
        for (int i = 0; i < 40 && AppShell.Main?.CurrentPage is null; i++) await Task.Delay(250);
        if (AppShell.Main is null) return;
        // Chuyển trang khi còn lớp phủ thì Shell để lại một lớp trong suốt chặn mọi cú chạm. Đang buộc cập nhật thì ở yên đó
        if (!await IPlatformApplication.Current!.Services.GetRequiredService<IVfOverlayService>().CloseAllAsync()) return;
        await AppShell.Main.GoToAsync(route);
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_shell);
#if MACCATALYST
        Platforms.MacCatalyst.MacWindow.Attach(window);
#elif WINDOWS
        Platforms.Windows.MainWindow.Attach(window);
#endif

#if VF_APPLE
        window.Activated += (_, _) => Platforms.Apple.Screen.FollowTheme();
        RequestedThemeChanged += (_, _) => Platforms.Apple.Screen.FollowTheme();
#endif

        // Tự động đồng bộ & khởi động lớp overlay ăn mừng toàn ứng dụng
        window.Created += (_, _) =>
        {
#if WINDOWS
            Platforms.Windows.Speech.Microphone.CloseWhenAway(IPlatformApplication.Current!.Services.GetRequiredService<VinaFlash.Application.Effects.SoundGate>());
#endif
            _autoSync.StartMonitoring();
#if VF_APPLE
            Platforms.Apple.Screen.FollowTheme();
#endif
            _rewardHost.Start();
#if WINDOWS
            Platforms.Windows.WindowsKeys.Attach(window);
            Platforms.Windows.CaptureHotkey.Attach(window);
            // Mở sẵn các tiếng khi app đã vẽ xong, để tiếng đầu tiên ở màn nào cũng kêu
            Dispatcher.DispatchDelayed(TimeSpan.FromSeconds(3), IPlatformApplication.Current!.Services.GetRequiredService<Services.Rewards.ISoundEffectService>().Preload);
#endif
#if DEBUG || VF_LAB
            Views.DevTools.LabScript.Start();
#endif
        };
        window.Resumed += (_, _) =>
        {
            SetEffectsActive(true);
            Tidying.Cancel();
            _ = _autoSync.SyncNowSilentAsync();
            _ = RefreshHomeAsync();
            Safely.Run(EraseAsync);
            Safely.Run(() => Services.Payments.PendingTopUp.ShowResultIfPaidAsync(IPlatformApplication.Current!.Services.GetRequiredService<IApiClient>()));
        };
        _ = WakeServerAsync();
        Safely.Run(EraseAsync);
        Safely.Run(() => IPlatformApplication.Current!.Services.GetRequiredService<Services.Updates.AppUpdates>().StartAsync());
        window.Stopped += (_, _) =>
        {
            SetEffectsActive(false);
            Tidying.WhenHidden();
            _ = _autoSync.SyncNowSilentAsync();
        };
        window.Destroying += (_, _) =>
        {
            _rewardHost.Stop();
#if WINDOWS
            Platforms.Windows.MainWindow.Leave();
#endif
            // Cửa sổ đã đóng, bài đã nằm trong máy: mất mạng thì thoát sớm, lần mở sau gửi tiếp
            var patience = OperatingSystem.IsWindows() ? TimeSpan.FromSeconds(0.7) : TimeSpan.FromSeconds(3);
            try
            {
                _autoSync.SyncNowSilentAsync().Wait(patience);
            }
            catch
            {
                // Không chặn tiến trình đóng ứng dụng nếu mạng chậm
            }
#if MACCATALYST
            // App chỉ có một cửa sổ: đóng cửa sổ là thoát, không nằm lại dưới Dock mà không mở lên được
            Environment.Exit(0);
#endif
        };

        return window;
    }

    private static Task EraseAsync() => IPlatformApplication.Current!.Services.GetRequiredService<LocalEraser>().RunAsync();

    /// <summary>App ở nền thì không chuyển động, không kêu.</summary>
    private static void SetEffectsActive(bool active)
    {
        Motion.SetAppActive(active);
        IPlatformApplication.Current?.Services.GetService<VinaFlash.Application.Effects.SoundGate>()?.SetAppActive(active);
    }

    /// <summary>Gọi /health ngầm để đánh thức máy chủ, rồi lấy số liệu trang chủ. Không chặn giao diện.</summary>
    private static async Task WakeServerAsync()
    {
        try
        {
            var services = IPlatformApplication.Current!.Services;
            await services.GetRequiredService<IApiClient>().PingAsync();
            await RefreshHomeAsync();
            await Services.Payments.PendingTopUp.ShowResultIfPaidAsync(services.GetRequiredService<IApiClient>());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private static async Task RefreshHomeAsync()
    {
        try
        {
            if (await IPlatformApplication.Current!.Services.GetRequiredService<IHomeSnapshotService>().RefreshAsync() is { } home) Services.Plans.PlanStore.HearAi(home.AiTutorEnabled);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }
}
