using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Dịch vụ hộp thoại dùng chung toàn hệ thống VinaFlash - thay thế DisplayAlert mặc định của OS.
/// </summary>
public interface IVfDialogService
{
    Task<bool> ConfirmAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        bool isDanger = false);

    Task AlertAsync(
        string title,
        string message,
        string? okText = null);

    /// <summary>Hỏi một dòng chữ; trả null nếu người dùng hủy.</summary>
    Task<string?> PromptAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        string? initialValue = null,
        string? placeholder = null,
        int maxLength = 200,
        Keyboard? keyboard = null);

    /// <summary>Chọn một trong vài mục; trả null nếu người dùng hủy.</summary>
    Task<string?> ChooseAsync(string title, IReadOnlyList<string> options, string? cancelText = null, IReadOnlyList<string>? icons = null);
}

public sealed class VfDialogService : IVfDialogService
{
    public async Task<bool> ConfirmAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        bool isDanger = false)
    {
        confirmText ??= AppStrings.XacNhan;
        cancelText ??= AppStrings.Cancel;
        if (Shell.Current is null) return false;

        var dialog = new VfDialogPage(title, message, confirmText, cancelText, isDanger);
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            await Shell.Current.Navigation.PushModalAsync(dialog, animated: false);
        });

        return await dialog.ResultTask;
    }

    public async Task AlertAsync(
        string title,
        string message,
        string? okText = null)
    {
        okText ??= AppStrings.DaHieu;
        if (Shell.Current is null) return;

        var dialog = new VfDialogPage(title, message, okText, null, isDanger: false);
        await MainThread.InvokeOnMainThreadAsync(async () =>
        {
            await Shell.Current.Navigation.PushModalAsync(dialog, animated: false);
        });

        await dialog.ResultTask;
    }

    public async Task<string?> PromptAsync(
        string title,
        string message,
        string? confirmText = null,
        string? cancelText = null,
        string? initialValue = null,
        string? placeholder = null,
        int maxLength = 200,
        Keyboard? keyboard = null)
    {
        confirmText ??= AppStrings.Luu;
        cancelText ??= AppStrings.Cancel;
        var dialog = new VfDialogPage(title, message, confirmText, cancelText, isDanger: false);
        dialog.UseInput(initialValue, placeholder, maxLength, keyboard);
        return await ShowAsync(dialog) ? dialog.InputText : null;
    }

    public async Task<string?> ChooseAsync(string title, IReadOnlyList<string> options, string? cancelText = null, IReadOnlyList<string>? icons = null)
    {
        cancelText ??= AppStrings.Cancel;
        var dialog = new VfDialogPage(title, string.Empty, string.Empty, cancelText, isDanger: false);
        dialog.UseOptions(options, icons);
        return await ShowAsync(dialog) ? dialog.Choice : null;
    }

    private static async Task<bool> ShowAsync(VfDialogPage dialog)
    {
        if (Shell.Current is null) return false;
        await MainThread.InvokeOnMainThreadAsync(() => Shell.Current.Navigation.PushModalAsync(dialog, animated: false));
        return await dialog.ResultTask;
    }
}
