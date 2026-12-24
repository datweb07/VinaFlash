using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Thanh điều hướng trên cùng thống nhất cho cả 4 tab chính:
/// luôn hiển thị Logo VinaFlash ở bên trái và nút chuyển Light/Dark gọn gàng ở bên phải.
/// </summary>
public partial class AppTopBar : ContentView
{
    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(
        nameof(Subtitle), typeof(string), typeof(AppTopBar), string.Empty);

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public AppTopBar()
    {
        InitializeComponent();
        UpdateThemeLabel();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => UpdateThemeLabel();
        }
    }

    private void OnToggleThemeTapped(object? sender, TappedEventArgs e)
    {
        var app = Microsoft.Maui.Controls.Application.Current;
        if (app is null) return;

        bool isDark = app.RequestedTheme == AppTheme.Dark;
        app.UserAppTheme = isDark ? AppTheme.Light : AppTheme.Dark;
        UpdateThemeLabel();
    }

    private void UpdateThemeLabel()
    {
        bool isDark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        ThemeLabel.Text = isDark ? AppStrings.Sang : AppStrings.Toi;
    }
}
