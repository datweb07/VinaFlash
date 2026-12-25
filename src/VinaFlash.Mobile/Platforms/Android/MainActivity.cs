using Android.App;
using Android.Content;
using Android.Content.PM;

namespace VinaFlash.Mobile;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
[IntentFilter([Intent.ActionView], Categories = [Intent.CategoryDefault, Intent.CategoryBrowsable],
    DataScheme = "vinaflash", DataHost = "invite")]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        MatchSystemBars();
        if (Microsoft.Maui.Controls.Application.Current is { } app) app.RequestedThemeChanged += OnThemeChanged;
        OpenInvite(Intent);
        OpenNotification(Intent);
    }

    protected override void OnDestroy()
    {
        if (Microsoft.Maui.Controls.Application.Current is { } app) app.RequestedThemeChanged -= OnThemeChanged;
        base.OnDestroy();
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => MatchSystemBars();

    // Giờ, pin và thanh cử chỉ theo nền của app, không theo nền của máy: hai bên có thể khác nhau
    private void MatchSystemBars()
    {
        if (Window is null) return;
        var bars = AndroidX.Core.View.WindowCompat.GetInsetsController(Window, Window.DecorView);
        bool light = Microsoft.Maui.Controls.Application.Current?.RequestedTheme != AppTheme.Dark;
        bars.AppearanceLightStatusBars = light;
        bars.AppearanceLightNavigationBars = light;
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenInvite(intent);
        OpenNotification(intent);
    }

    // Chạm vào thông báo thì mở đúng màn hình
    private static void OpenNotification(Intent? intent)
    {
        var route = intent?.GetStringExtra(Platforms.Android.AndroidReminders.RouteExtra);
        if (string.IsNullOrEmpty(route)) return;
        intent!.RemoveExtra(Platforms.Android.AndroidReminders.RouteExtra);
        App.OpenRoute(route);
    }

    // Mở từ liên kết hoặc mã QR mời bạn
    private static void OpenInvite(Intent? intent)
    {
        var code = intent?.Data is { Scheme: "vinaflash", Host: "invite" } data ? data.GetQueryParameter("code") : null;
        if (string.IsNullOrWhiteSpace(code)) return;
        intent!.SetData(null);
        App.OpenInvite(code);
    }

#if DEBUG
    // Chỉ bản debug: mở thẳng một trang để chụp màn hình bằng adb, ví dụ
    // adb shell am start -S -n <gói>/<activity> --es vf_route component-gallery
    protected override void OnPostResume()
    {
        base.OnPostResume();
        var route = Intent?.GetStringExtra("vf_route");
        if (string.IsNullOrEmpty(route)) return;
        Intent!.RemoveExtra("vf_route");
        new Android.OS.Handler(Android.OS.Looper.MainLooper!).PostDelayed(
            () => _ = Shell.Current?.GoToAsync(route), 4000);
    }
#endif
}
