using VinaFlash.Application.Speaking;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using Windows.Devices.Enumeration;
using Windows.Security.Authorization.AppCapabilityAccess;

namespace VinaFlash.Mobile.Platforms.Windows.Speech;

/// <summary>Xin phép dùng micro và đổi mọi trục trặc của micro thành câu người học hiểu được.</summary>
internal static class MicAccess
{
    private const string ExplainedKey = "vf_mic_explained";

    /// <summary>Trả về null khi được dùng micro. Lần đầu có một câu giải thích trước khi mở.</summary>
    public static async Task<SpeechRecognitionResult?> AskAsync(IVfDialogService? dialogs = null)
    {
        if (!Preferences.Default.Get(ExplainedKey, false))
        {
            dialogs ??= IPlatformApplication.Current!.Services.GetRequiredService<IVfDialogService>();
            if (!await dialogs.ConfirmAsync(AppStrings.CapQuyenMicroDeLuyenNoi, AppStrings.MicroWindowsGiaiThich, AppStrings.Continue, AppStrings.Later))
                return new SpeechRecognitionResult(false, string.Empty, "MICROPHONE_PERMISSION_DENIED", AppStrings.MicroChuaBat);
            Preferences.Default.Set(ExplainedKey, true);
        }

        return await IsDeniedAsync() ? Explain(MicProblem.Denied) : null;
    }

    private static async Task<bool> IsDeniedAsync()
    {
        try
        {
            // Bản Store: hỏi theo quyền của gói. DeviceAccessInformation trả lời "bị từ chối" cả khi Windows chưa hỏi người học lần nào
            if (AppInfo.Current.PackagingModel == AppPackagingModel.Packaged && OperatingSystem.IsWindowsVersionAtLeast(10, 0, 18362))
            {
                var microphone = AppCapability.Create("microphone");
                var access = microphone.CheckAccess();
                if (access == AppCapabilityAccessStatus.UserPromptRequired)
                    access = await MainThread.InvokeOnMainThreadAsync(() => microphone.RequestAccessAsync().AsTask()); // hộp hỏi của Windows cần luồng giao diện
                return access is AppCapabilityAccessStatus.DeniedByUser or AppCapabilityAccessStatus.DeniedBySystem;
            }

            var status = DeviceAccessInformation.CreateFromDeviceClass(DeviceClass.AudioCapture).CurrentStatus;
            return status is DeviceAccessStatus.DeniedByUser or DeviceAccessStatus.DeniedBySystem;
        }
        catch (Exception ex)
        {
            // Không hỏi được thì cứ mở micro, bị chặn sẽ có mã lỗi riêng
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return false;
        }
    }

    public static SpeechRecognitionResult Explain(MicProblem problem) => problem switch
    {
        MicProblem.Denied => new(false, string.Empty, "MICROPHONE_PERMISSION_DENIED", AppStrings.MicroBiTatTrongWindows, PermissionDeniedPermanently: true),
        MicProblem.Missing => new(false, string.Empty, "MIC_MISSING", AppStrings.ChuaCamMicro),
        MicProblem.Lost => new(false, string.Empty, "MIC_LOST", AppStrings.MicroVuaBiRut),
        _ => new(false, string.Empty, "MIC_BUSY", AppStrings.MicroBiAppKhacGiu)
    };

    /// <summary>Mở đúng trang quyền micro của Windows.</summary>
    public static Task OpenSettingsAsync() => Launcher.Default.OpenAsync("ms-settings:privacy-microphone");
}
