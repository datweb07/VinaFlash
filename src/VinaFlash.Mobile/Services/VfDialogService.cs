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
        string confirmText = "Xác nhận",
        string cancelText = "Hủy",
        bool isDanger = false);

    Task AlertAsync(
        string title,
        string message,
        string okText = "Đã hiểu");

    /// <summary>Hỏi một dòng chữ; trả null nếu người dùng hủy.</summary>
    Task<string?> PromptAsync(
        string title,
        string message,
        string confirmText = "Lưu",
        string cancelText = "Hủy",
        string? initialValue = null,
        string? placeholder = null,
        int maxLength = 200,
        Keyboard? keyboard = null);

    /// <summary>Chọn một trong vài mục; trả null nếu người dùng hủy.</summary>
    Task<string?> ChooseAsync(string title, IReadOnlyList<string> options, string cancelText = "Hủy");
}

public sealed class VfDialogService : IVfDialogService
{
    public async Task<bool> ConfirmAsync(
        string title,
        string message,
        string confirmText = "Xác nhận",
        string cancelText = "Hủy",
        bool isDanger = false)
    {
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
        string okText = "Đã hiểu")
    {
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
        string confirmText = "Lưu",
        string cancelText = "Hủy",
        string? initialValue = null,
        string? placeholder = null,
        int maxLength = 200,
        Keyboard? keyboard = null)
    {
        var dialog = new VfDialogPage(title, message, confirmText, cancelText, isDanger: false);
        dialog.UseInput(initialValue, placeholder, maxLength, keyboard);
        return await ShowAsync(dialog) ? dialog.InputText : null;
    }

    public async Task<string?> ChooseAsync(string title, IReadOnlyList<string> options, string cancelText = "Hủy")
    {
        var dialog = new VfDialogPage(title, string.Empty, string.Empty, cancelText, isDanger: false);
        dialog.UseOptions(options);
        return await ShowAsync(dialog) ? dialog.Choice : null;
    }

    private static async Task<bool> ShowAsync(VfDialogPage dialog)
    {
        if (Shell.Current is null) return false;
        await MainThread.InvokeOnMainThreadAsync(() => Shell.Current.Navigation.PushModalAsync(dialog, animated: false));
        return await dialog.ResultTask;
    }
}
