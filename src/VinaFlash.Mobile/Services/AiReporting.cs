using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>Báo một câu do AI viết, rồi ẩn câu đó đi trên máy này. Microsoft Store bắt buộc có (chính sách 11.16).</summary>
public static class AiReporting
{
    private const string HiddenKey = "ai.hidden";
    private const int MostHidden = 200;

    public static IReadOnlyList<(AiReportReason Reason, string Text)> Reasons =>
    [
        (AiReportReason.Offensive, AppStrings.BaoAiXucPham), (AiReportReason.Harmful, AppStrings.BaoAiGayHai),
        (AiReportReason.Wrong, AppStrings.BaoAiSai), (AiReportReason.Other, AppStrings.LyDoKhac)
    ];

    public static bool IsHidden(Guid? message) => message is { } id && Hidden().Contains(id.ToString("N"));

    /// <summary>Hỏi lý do rồi gửi. True là đã nhận, câu này nên ẩn.</summary>
    public static async Task<bool> AskAsync(Guid message)
    {
        string? picked = await Service<IVfDialogService>().ChooseAsync(AppStrings.BaoAiHoi, [.. Reasons.Select(r => r.Text)]);
        if (picked is null || !await SendAsync(new CreateAiReportRequest(Reasons.First(r => r.Text == picked).Reason, MessageId: message))) return false;
        Preferences.Default.Set(HiddenKey, string.Join(',', Hidden().Append(message.ToString("N")).Distinct().TakeLast(MostHidden)));
        return true;
    }

    /// <summary>Gửi báo cáo. Máy chủ cũ chưa nhận thì mở trang góp ý, chỉ kèm mã của câu, không kèm nội dung.</summary>
    public static async Task<bool> SendAsync(CreateAiReportRequest report)
    {
        var api = Service<IApiClient>();
        var toast = Service<IVfOverlayService>();
        var sent = await api.ReportAiAsync(report);
        if (sent.IsSuccess)
        {
            toast.Toast(AppStrings.BaoAiDaGui);
            return true;
        }

        if (sent.ErrorCode is "HTTP_404" or "HTTP_405"
            && (await api.GetAuthFeaturesAsync()).Value?.WebUrl is { Length: > 0 } web
            && await Launcher.Default.TryOpenAsync($"{web.TrimEnd('/')}/feedback?ai={report.MessageId ?? report.ExerciseId:N}"))
        {
            toast.Toast(AppStrings.BaoAiQuaWeb);
            return true;
        }

        toast.Toast(sent.UserMessage(AppStrings.BaoAiChuaGui), ToastTone.Error);
        return false;
    }

    public static void ForgetHidden() => Preferences.Default.Remove(HiddenKey);

    private static string[] Hidden() => Preferences.Default.Get(HiddenKey, "").Split(',', StringSplitOptions.RemoveEmptyEntries);

    private static T Service<T>() where T : notnull => IPlatformApplication.Current!.Services.GetRequiredService<T>();
}
