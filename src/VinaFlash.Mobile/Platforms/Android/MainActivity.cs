using Android.App;
using Android.Content.PM;

namespace VinaFlash.Mobile;

[Activity(
    Theme = "@style/Maui.SplashTheme",
    MainLauncher = true,
    LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode | ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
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
