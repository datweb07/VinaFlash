using System.Net.Http.Json;
using VinaFlash.Application.Common;
using VinaFlash.Mobile.Config;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Báo có bản mới, mỗi phiên bản một lần, rồi mở trang tải. Không tự tải hay cài.
/// Bản cài từ cửa hàng thì để cửa hàng cập nhật nên không báo.
/// </summary>
public static class AppUpdate
{
    private const string AskedKey = "update_asked";

    public static async Task OfferAsync(IVfDialogService dialogs)
    {
        if (FromStore()) return;
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            var latest = await http.GetFromJsonAsync<LatestAppDto>($"{ApiConfig.BaseUrl}/api/app/latest");
            if (latest?.DownloadUrl is null || !AppVersion.IsNewer(latest.Version, AppInfo.Current.VersionString)) return;
            if (!AppPlatform.HasFileFor(latest, ThisDevice.Platform)) return;
            if (Preferences.Default.Get(AskedKey, "") == latest.Version) return;

            await MainThread.InvokeOnMainThreadAsync(async () =>
            {
                // Chỉ hỏi ở trang chính, không chen ngang bài học hay lúc trả tiền
                if (Shell.Current is not { Navigation: { NavigationStack.Count: <= 1, ModalStack.Count: 0 } }) return;
                Preferences.Default.Set(AskedKey, latest.Version);
                if (await dialogs.ConfirmAsync(AppStrings.CoBanMoi, string.Format(AppStrings.BanMoiFormat, latest.Version), AppStrings.TaiBanMoi, AppStrings.DeLucKhac))
                {
                    await Launcher.Default.TryOpenAsync(latest.DownloadUrl);
                }
            });
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private static bool FromStore()
    {
#if VF_DEV || VF_APPSTORE
        return true;
#elif ANDROID
        var context = Android.App.Application.Context;
#pragma warning disable CA1422 // Android 10 trở xuống chỉ có cách cũ
        string? installer = OperatingSystem.IsAndroidVersionAtLeast(30)
            ? context.PackageManager?.GetInstallSourceInfo(context.PackageName!).InstallingPackageName
            : context.PackageManager?.GetInstallerPackageName(context.PackageName!);
#pragma warning restore CA1422
        return installer is "com.apkpure.aegon" or "com.uptodown" or "com.uptodown.installer" or "cm.aptoide.pt"
            or "com.sec.android.app.samsungapps" or "com.android.vending";
#elif WINDOWS
        return AppInfo.Current.PackagingModel == AppPackagingModel.Packaged;
#elif VF_APPLE
        return false; // bản gửi App Store có cờ VF_APPSTORE riêng ở trên
#else
        return true;
#endif
    }
}
