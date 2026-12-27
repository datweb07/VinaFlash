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
    DataScheme = LinkScheme, DataHosts = ["invite", "payment"])]
public class MainActivity : MauiAppCompatActivity
{
    // Bản thử có đường liên kết riêng để không tranh với bản thật cài cùng máy
#if VF_DEV
    private const string LinkScheme = "vinaflashdev";
#else
    private const string LinkScheme = "vinaflash";
#endif

    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
#if VF_LAB
        ApplyLab();
#endif
        base.OnCreate(savedInstanceState);
        MatchSystemBars();
        if (Microsoft.Maui.Controls.Application.Current is { } app) app.RequestedThemeChanged += OnThemeChanged;
        OpenInvite(Intent);
        OpenPayment(Intent);
        OpenNotification(Intent);
    }

#if VF_LAB
    // Chỉ bản phòng thử: chạy kịch bản và thử cỡ chữ mà không đổi cài đặt của máy, ví dụ
    // adb shell am start -S -n <gói>/<activity> --es vf_script "dark:0" --ef vf_font 1.3
    private void ApplyLab()
    {
        System.Environment.SetEnvironmentVariable("VF_SCRIPT", Intent?.GetStringExtra("vf_script"));
        float scale = Intent?.GetFloatExtra("vf_font", 0) ?? 0;
        if (scale <= 0 || Resources is not { Configuration: { } now } resources) return;
        var config = new Android.Content.Res.Configuration(now) { FontScale = scale };
#pragma warning disable CA1422, CS0618
        resources.UpdateConfiguration(config, resources.DisplayMetrics);
#pragma warning restore CA1422, CS0618
    }
#endif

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
        // Từ Android 15 hai thanh luôn trong suốt. Máy cũ hơn giữ màu của chủ đề hệ thống, nên nền sáng thành chữ đen trên thanh xanh đậm
        if (OperatingSystem.IsAndroidVersionAtLeast(35)) return;
        var canvas = Microsoft.Maui.Platform.ColorExtensions.ToPlatform(Components.ThemeTokenHelper.Get(light ? "CanvasLight" : "CanvasDark"));
#pragma warning disable CA1422, CS0618
        Window.SetStatusBarColor(canvas);
        Window.SetNavigationBarColor(canvas);
#pragma warning restore CA1422, CS0618
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenInvite(intent);
        OpenPayment(intent);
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

    // App ngân hàng đưa người dùng quay lại sau khi chuyển tiền. Liên kết chỉ mở màn hình, không xác nhận gì cả
    private static void OpenPayment(Intent? intent)
    {
        if (intent?.Data is not { Scheme: LinkScheme, Host: "payment" } data) return;
        bool known = Guid.TryParse(data.GetQueryParameter("order"), out var id);
        intent.SetData(null);
        if (known && Views.PaymentPage.Showing != id) App.OpenRoute($"payment?order={id:N}");
    }

    // Mở từ liên kết hoặc mã QR mời bạn
    private static void OpenInvite(Intent? intent)
    {
        var code = intent?.Data is { Scheme: LinkScheme, Host: "invite" } data ? data.GetQueryParameter("code") : null;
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
