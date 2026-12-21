using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nút gạt Toggle chuẩn VinaFlash (bo tròn 16dp, nền xanh #58CC02 khi bật, trượt mượt mà không dùng native Switch lệch màu).
/// </summary>
public partial class VfToggleSwitch : ContentView
{
    public static readonly BindableProperty IsToggledProperty = BindableProperty.Create(
        nameof(IsToggled),
        typeof(bool),
        typeof(VfToggleSwitch),
        false,
        BindingMode.TwoWay,
        propertyChanged: (b, _, _) => ((VfToggleSwitch)b).UpdateVisual(animate: true));

    public static readonly BindableProperty ToggledCommandProperty = BindableProperty.Create(
        nameof(ToggledCommand),
        typeof(ICommand),
        typeof(VfToggleSwitch));

    public bool IsToggled
    {
        get => (bool)GetValue(IsToggledProperty);
        set => SetValue(IsToggledProperty, value);
    }

    public ICommand? ToggledCommand
    {
        get => (ICommand?)GetValue(ToggledCommandProperty);
        set => SetValue(ToggledCommandProperty, value);
    }

    public VfToggleSwitch()
    {
        InitializeComponent();
        UpdateVisual(animate: false);
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => UpdateVisual(animate: false);
        }
    }

    private void OnToggledTapped(object? sender, TappedEventArgs e)
    {
        if (ToggledCommand is not null)
        {
            if (ToggledCommand.CanExecute(null))
            {
                ToggledCommand.Execute(null);
            }
            return;
        }

        IsToggled = !IsToggled;
    }

    private void UpdateVisual(bool animate)
    {
        var trackOn = ThemeTokenHelper.GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#58CC02"));
        var borderOn = ThemeTokenHelper.GetColor("PrimaryShadowLight", "PrimaryShadowDark", Color.FromArgb("#58A700"));
        var trackOff = ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"));

        TrackBorder.BackgroundColor = IsToggled ? trackOn : trackOff;
        TrackBorder.Stroke = new SolidColorBrush(IsToggled ? borderOn : trackOff);

        double targetX = IsToggled ? 22 : 0;
        if (animate && IsLoaded)
        {
            ThumbView.TranslateToAsync(targetX, 0, 150, Easing.CubicOut);
        }
        else
        {
            ThumbView.TranslationX = targetX;
        }
    }
}
