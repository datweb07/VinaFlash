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
        OpenInvite(Intent);
    }

    protected override void OnNewIntent(Intent? intent)
    {
        base.OnNewIntent(intent);
        OpenInvite(intent);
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
