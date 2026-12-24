using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Hộp thoại dùng chung toàn hệ thống theo bộ token Dialog của VinaFlash (bo góc 24, viền 2dp, nút 3D Nunito).
/// </summary>
public partial class VfDialogPage : ContentPage
{
    private readonly TaskCompletionSource<bool> _tcs = new();
    private bool _closed;

    public Task<bool> ResultTask => _tcs.Task;

    public VfDialogPage(
        string title,
        string message,
        string confirmText,
        string? cancelText,
        bool isDanger)
    {
        InitializeComponent();

        TitleLabel.Text = title;
        MessageLabel.Text = message;
        MessageLabel.IsVisible = !string.IsNullOrWhiteSpace(message);

        // Icon & màu nhấn theo ngữ cảnh (Cảnh báo đỏ / Thông tin xanh lam)
        var (badgeBg, iconColor, iconData) = isDanger
            ? (
                ThemeTokenHelper.GetColor("ErrorSoftLight", "ErrorSoftDark", Color.FromArgb("#FFDFE0")),
                ThemeTokenHelper.GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B")),
                "M13,14H11V9H13M13,18H11V16H13M1,21H23L12,2L1,21Z"
            )
            : (
                ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF")),
                ThemeTokenHelper.GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6")),
                "M13,9H11V7H13M13,17H11V11H13M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2Z"
            );

        IconBadge.BackgroundColor = badgeBg;
        IconPath.Fill = new SolidColorBrush(iconColor);
        IconPath.Data = (Microsoft.Maui.Controls.Shapes.Geometry?)new Microsoft.Maui.Controls.Shapes.PathGeometryConverter().ConvertFromInvariantString(iconData);

        ConfirmButton.Text = confirmText.ToUpperInvariant();
        ConfirmButton.Tone = isDanger ? ComponentTone.Error : ComponentTone.Success;
        ConfirmButton.Command = new Command(async () => await CloseAsync(true));

        if (!string.IsNullOrWhiteSpace(cancelText))
        {
            CancelButton.Text = cancelText.ToUpperInvariant();
            CancelButton.IsVisible = true;
            CancelButton.Command = new Command(async () => await CloseAsync(false));
        }
        else
        {
            CancelButton.IsVisible = false;
        }
    }

    /// <summary>Chữ người dùng đã nhập (hộp thoại nhập liệu).</summary>
    public string InputText => Input.Text ?? string.Empty;

    /// <summary>Lựa chọn đã bấm (hộp thoại chọn), null nếu hủy.</summary>
    public string? Choice { get; private set; }

    public void UseInput(string? initialValue, string? placeholder, int maxLength, Keyboard? keyboard)
    {
        InputBox.IsVisible = true;
        Input.Text = initialValue ?? string.Empty;
        Input.Placeholder = placeholder ?? string.Empty;
        Input.MaxLength = maxLength;
        Input.Keyboard = keyboard ?? Keyboard.Default;
        SemanticProperties.SetDescription(Input, TitleLabel.Text);
    }

    public void UseOptions(IReadOnlyList<string> options, IReadOnlyList<string>? icons = null)
    {
        ConfirmButton.IsVisible = false;
        Options.IsVisible = true;
        for (int i = 0; i < options.Count; i++)
        {
            var option = options[i];
            Options.Add(new OutlinedButton
            {
                Text = option,
                IconSource = icons is null ? null : ImageSource.FromFile(icons[i]),
                Tone = ComponentTone.Accent,
                Command = new Command(async () =>
                {
                    Choice = option;
                    await CloseAsync(true);
                })
            });
        }
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        DialogCard.Scale = 0.92;
        DialogCard.Opacity = 0;
        _ = Task.WhenAll(
            DialogCard.ScaleToAsync(1.0, 160, Easing.CubicOut),
            DialogCard.FadeToAsync(1.0, 140, Easing.CubicOut));
    }

    protected override bool OnBackButtonPressed()
    {
        _ = CloseAsync(false);
        return true;
    }

    private void OnBackdropTapped(object? sender, TappedEventArgs e)
    {
        _ = CloseAsync(false);
    }

    private async Task CloseAsync(bool result)
    {
        if (_closed) return;
        _closed = true;

        try
        {
            if (Shell.Current?.Navigation.ModalStack.Contains(this) == true)
            {
                await Shell.Current.Navigation.PopModalAsync(animated: false);
            }
        }
        finally
        {
            _tcs.TrySetResult(result);
        }
    }
}
