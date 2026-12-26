using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>Lần đầu dùng AI thì hỏi một câu rồi ghi vào đúng chỗ của trang Quyền riêng tư, sau đó làm lại việc vừa bị từ chối.</summary>
public static class AiConsent
{
    public static async Task<Result<T>> WithAsync<T>(Func<Task<Result<T>>> call)
    {
        var result = await call();
        return result.ErrorCode == "AI_CONSENT_REQUIRED" && await AskAsync() ? await call() : result;
    }

    private static async Task<bool> AskAsync()
    {
        var services = IPlatformApplication.Current!.Services;
        if (!await services.GetRequiredService<IVfDialogService>().ConfirmAsync(AppStrings.DongYAi, AppStrings.DongYAiMoTa, AppStrings.DongYAiNut, AppStrings.Later)) return false;
        var api = services.GetRequiredService<IApiClient>();
        return (await api.GetPrivacyStatusAsync()).Value is { } now && (await api.UpdatePrivacyConsentsAsync(new UpdateConsentsRequest(
            now.BirthYear, false, now.MicrophoneConsentGranted, true, now.AnalyticsConsentGranted))).IsSuccess;
    }
}
