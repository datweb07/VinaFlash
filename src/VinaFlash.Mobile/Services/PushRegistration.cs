using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Đăng ký mã thiết bị FCM sau khi đăng nhập. Bản build không kèm google-services.json thì bỏ qua.
/// Đăng xuất thì máy chủ tự vô hiệu mã.
/// </summary>
public static class PushRegistration
{
    public static void Sync()
    {
#if ANDROID
        try
        {
            if (Firebase.FirebaseApp.InitializeApp(global::Android.App.Application.Context) is null) return;
            Firebase.Messaging.FirebaseMessaging.Instance.GetToken().AddOnCompleteListener(new TokenListener());
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
#endif
    }

    public static async Task RegisterAsync(string token)
    {
        try
        {
            var services = IPlatformApplication.Current!.Services;
            if (await services.GetRequiredService<ITokenStorageService>().GetCachedUserAsync() is null) return;
            await services.GetRequiredService<IApiClient>().RegisterDeviceTokenAsync(
                new RegisterDeviceTokenRequest(token, VinaFlash.Domain.Enums.DevicePlatform.Android, DeviceInfo.Current.Model));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

#if ANDROID
    private sealed class TokenListener : Java.Lang.Object, global::Android.Gms.Tasks.IOnCompleteListener
    {
        public void OnComplete(global::Android.Gms.Tasks.Task task)
        {
            if (task.IsSuccessful && task.Result?.ToString() is { Length: > 0 } token) _ = RegisterAsync(token);
        }
    }
#endif
}
