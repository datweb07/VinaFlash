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

/// <summary>Lớp vỏ mỏng trên <see cref="IVfOverlayService"/> để các trang cũ không phải sửa cùng lúc.</summary>
public sealed class VfDialogService(IVfOverlayService overlays) : IVfDialogService
{
    public Task<bool> ConfirmAsync(string title, string message, string? confirmText = null, string? cancelText = null, bool isDanger = false) =>
        MainThread.InvokeOnMainThreadAsync(() => overlays.DialogAsync(
            new VfDialogPage(title, message, confirmText ?? AppStrings.XacNhan, cancelText ?? AppStrings.Cancel, isDanger)));

    public Task AlertAsync(string title, string message, string? okText = null) =>
        MainThread.InvokeOnMainThreadAsync(() => overlays.DialogAsync(
            new VfDialogPage(title, message, okText ?? AppStrings.DaHieu, null, isDanger: false)));

    public Task<string?> PromptAsync(string title, string message, string? confirmText = null, string? cancelText = null,
        string? initialValue = null, string? placeholder = null, int maxLength = 200, Keyboard? keyboard = null) =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            var dialog = new VfDialogPage(title, message, confirmText ?? AppStrings.Luu, cancelText ?? AppStrings.Cancel, isDanger: false);
            dialog.UseInput(initialValue, placeholder, maxLength, keyboard);
            return await overlays.DialogAsync(dialog) ? dialog.InputText : null;
        });

    /// <summary>Chọn một trong nhiều mục là việc của bảng đáy, không phải hộp thoại.</summary>
    public Task<string?> ChooseAsync(string title, IReadOnlyList<string> options, string? cancelText = null, IReadOnlyList<string>? icons = null) =>
        MainThread.InvokeOnMainThreadAsync(async () =>
        {
            string? choice = null;
            var list = new VerticalStackLayout { Spacing = DesignTokens.Space12 };
            for (int i = 0; i < options.Count; i++)
            {
                string option = options[i];
                list.Add(new OutlinedButton
                {
                    Text = option,
                    IconSource = icons is null ? null : ImageSource.FromFile(icons[i]),
                    Tone = ComponentTone.Accent,
                    Command = Safely.Command(async () =>
                    {
                        choice = option;
                        await overlays.CloseSheetAsync();
                    })
                });
            }

            list.Add(new OutlinedButton
            {
                Text = cancelText ?? AppStrings.Cancel,
                IsTextOnly = true,
                Command = Safely.Command(async () => await overlays.CloseSheetAsync())
            });
            View content = options.Count > 6 ? new ScrollView { Content = list, MaximumHeightRequest = 440 } : list;
            await overlays.SheetAsync(title, null, content);
            return choice;
        });
}
