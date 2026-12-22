using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Dịch vụ hộp thoại dùng chung toàn hệ thống VinaFlash — thay thế DisplayAlert mặc định của OS.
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
}
