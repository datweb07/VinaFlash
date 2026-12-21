using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile;

public partial class App : Microsoft.Maui.Controls.Application
{
    private readonly AppShell _shell;
    private readonly IAutoSyncCoordinator _autoSync;

    public App(AppShell shell, IAutoSyncCoordinator autoSync)
    {
        InitializeComponent();
        _shell = shell;
        _autoSync = autoSync;
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        var window = new Window(_shell);

        // Tự động đồng bộ khi mở app, quay lại app, ẩn app hoặc thoát app
        window.Created += (_, _) => _autoSync.StartMonitoring();
        window.Resumed += (_, _) => _ = _autoSync.SyncNowSilentAsync();
        window.Stopped += (_, _) => _ = _autoSync.SyncNowSilentAsync();
        window.Destroying += (_, _) =>
        {
            try
            {
                _autoSync.SyncNowSilentAsync().Wait(TimeSpan.FromSeconds(3));
            }
            catch
            {
                // Không chặn tiến trình đóng ứng dụng nếu mạng chậm
            }
        };

        return window;
    }
}
