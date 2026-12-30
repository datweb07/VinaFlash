using System.Windows.Input;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Nút gạt Toggle chuẩn VinaFlash (bo tròn 16dp, nền xanh #58CC02 khi bật, trượt mượt mà không dùng native Switch lệch màu).
/// </summary>
public partial class VfToggleSwitch : ContentView, ITestName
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

    public static readonly BindableProperty LabelProperty = BindableProperty.Create(
        nameof(Label),
        typeof(string),
        typeof(VfToggleSwitch),
        string.Empty,
        propertyChanged: (b, _, _) => ((VfToggleSwitch)b).Describe());

    /// <summary>Tên công tắc cho trình đọc màn hình; component tự đọc thêm đang bật hay đang tắt.</summary>
    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    string? ITestName.TestName => Label;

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
        this.OnDesignThemeChanged(() => UpdateVisual(animate: false), painted: true);
    }

    private void OnToggledTapped(object? sender, EventArgs e)
    {
        var services = IPlatformApplication.Current?.Services;
        services?.GetService<ISoundEffectService>()?.Play(SoundEffect.Toggle);
        services?.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Select);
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

    private void Describe() => SemanticProperties.SetDescription(Touch,
        string.Format(IsToggled ? AppStrings.CongTacBatFormat : AppStrings.CongTacTatFormat, Label));

    private void UpdateVisual(bool animate)
    {
        Describe();
        var trackOn = ThemeTokenHelper.Themed("Primary");
        var borderOn = ThemeTokenHelper.Themed("PrimaryShadow");
        var trackOff = ThemeTokenHelper.Themed("Border");

        double targetX = IsToggled ? 22 : 0;
        var track = IsToggled ? trackOn : trackOff;
        TrackBorder.Stroke = new SolidColorBrush(IsToggled ? borderOn : trackOff);
        if (animate && IsLoaded)
        {
            _ = Motion.Tint(TrackBorder, "tint", TrackBorder.BackgroundColor, track, c => TrackBorder.BackgroundColor = c);
            _ = Motion.Value(ThumbView, "thumb", ThumbView.TranslationX, targetX, MotionTokens.Quick, x => ThumbView.TranslationX = x);
            return;
        }

        TrackBorder.BackgroundColor = track;
        ThumbView.TranslationX = targetX;
    }
}
