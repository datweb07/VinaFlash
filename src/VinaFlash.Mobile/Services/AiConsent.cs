using VinaFlash.Application.Common;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Lần đầu dùng AI thì hỏi năm sinh và xin đồng ý, ghi vào đúng chỗ của trang Quyền riêng tư, sau đó làm lại việc vừa bị từ chối.
/// </summary>
public static class AiConsent
{
    public static async Task<Result<T>> WithAsync<T>(Func<Task<Result<T>>> call)
    {
        var result = await call();
        if (result.ErrorCode == "AI_BIRTH_YEAR_REQUIRED" && await AskBirthYearAsync()) result = await call();
        return result.ErrorCode == "AI_CONSENT_REQUIRED" && await AskAsync() ? await call() : result;
    }

    /// <summary>Ghi năm sinh, giữ nguyên các lựa chọn khác.</summary>
    public static Task<Result<PrivacyComplianceStatusDto>> SaveBirthYearAsync(int year) => ChangeAsync(now => new UpdateConsentsRequest(
        year, false, now.MicrophoneConsentGranted, now.AiTutorConsentGranted, now.AnalyticsConsentGranted));

    /// <summary>Ghi lời đồng ý với đúng bản lời xin phép đang hiện.</summary>
    public static Task<Result<PrivacyComplianceStatusDto>> AgreeAsync() => ChangeAsync(now => new UpdateConsentsRequest(
        now.BirthYear, false, now.MicrophoneConsentGranted, true, now.AnalyticsConsentGranted, PrivacyAndModerationPolicy.AiConsentVersion));

    /// <summary>Đọc năm sinh người học gõ; null là chưa hợp lệ.</summary>
    public static int? ReadBirthYear(string? text) =>
        int.TryParse(text?.Trim(), out int year) && year >= 1900 && year <= DateTime.Now.Year ? year : null;

    private static async Task<Result<PrivacyComplianceStatusDto>> ChangeAsync(Func<PrivacyComplianceStatusDto, UpdateConsentsRequest> change)
    {
        var api = Services.GetRequiredService<IApiClient>();
        var now = await api.GetPrivacyStatusAsync();
        return now.Value is null ? now : await api.UpdatePrivacyConsentsAsync(change(now.Value));
    }

    private static async Task<bool> AskBirthYearAsync()
    {
        string? typed = await Services.GetRequiredService<IVfDialogService>().PromptAsync(AppStrings.BongCanTuoi, string.Format(AppStrings.BongCanTuoiMoTaFormat, 18), AppStrings.BongXacNhan, AppStrings.Later, placeholder: AppStrings.BongNamSinh, maxLength: 4, keyboard: Keyboard.Numeric);
        if (typed is null) return false;
        if (ReadBirthYear(typed) is { } year) return (await SaveBirthYearAsync(year)).IsSuccess;
        Services.GetRequiredService<IVfOverlayService>().Toast(AppStrings.BongNamSinhSai, Components.ToastTone.Error);
        return false;
    }

    private static async Task<bool> AskAsync() =>
        await Services.GetRequiredService<IVfDialogService>().ConfirmAsync(AppStrings.DongYAi, AppStrings.DongYAiMoTa, AppStrings.DongYAiNut, AppStrings.Later) && (await AgreeAsync()).IsSuccess;

    private static IServiceProvider Services => IPlatformApplication.Current!.Services;
}
