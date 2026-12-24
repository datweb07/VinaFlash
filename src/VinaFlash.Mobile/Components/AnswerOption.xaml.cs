using VinaFlash.Mobile.Resources.Strings;
using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ô lựa chọn đáp án chuẩn VinaFlash hỗ trợ 4 trạng thái: Default / Selected / Correct / Wrong.
/// </summary>
public partial class AnswerOption : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(AnswerOption), string.Empty);

    public static readonly BindableProperty LeadingBadgeProperty = BindableProperty.Create(
        nameof(LeadingBadge), typeof(string), typeof(AnswerOption), string.Empty);

    public static readonly BindableProperty StateProperty = BindableProperty.Create(
        nameof(State), typeof(AnswerOptionState), typeof(AnswerOption), AnswerOptionState.Default,
        propertyChanged: (b, _, _) => ((AnswerOption)b).ApplyState());

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(AnswerOption));

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(AnswerOption));

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public string LeadingBadge
    {
        get => (string)GetValue(LeadingBadgeProperty);
        set => SetValue(LeadingBadgeProperty, value);
    }

    public AnswerOptionState State
    {
        get => (AnswerOptionState)GetValue(StateProperty);
        set => SetValue(StateProperty, value);
    }

    public ICommand? Command
    {
        get => (ICommand?)GetValue(CommandProperty);
        set => SetValue(CommandProperty, value);
    }

    public object? CommandParameter
    {
        get => GetValue(CommandParameterProperty);
        set => SetValue(CommandParameterProperty, value);
    }

    public AnswerOption()
    {
        InitializeComponent();
        ApplyState();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyState();
        }
    }

    private void ApplyState()
    {
        // Ô đã nối xong không nhận chạm nữa
        InputTransparent = State == AnswerOptionState.Matched;
        SemanticProperties.SetHint(this, State == AnswerOptionState.Matched ? AppStrings.DaNoiDung : string.Empty);
        var textPrimary = ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B"));
        var borderDefault = ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"));
        var canvas = ThemeTokenHelper.GetColor("CanvasLight", "CanvasDark", Colors.White);

        switch (State)
        {
            case AnswerOptionState.Selected:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Accent);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false; // chỉ nền và viền xanh cho biết đang chọn
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
            case AnswerOptionState.Correct:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Success);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = true;
                CheckIcon.Fill = new SolidColorBrush(textPrimary);
                WrongIcon.IsVisible = false;
                StatusLabel.Text = AppStrings.Dung;
                StatusLabel.TextColor = textPrimary;
                StatusLabel.IsVisible = true;
                break;
            }
            case AnswerOptionState.Wrong:
            {
                var (bg, _, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Error);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = new SolidColorBrush(border);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(textPrimary);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = true;
                WrongIcon.Fill = new SolidColorBrush(textPrimary);
                StatusLabel.Text = AppStrings.Sai;
                StatusLabel.TextColor = textPrimary;
                StatusLabel.IsVisible = true;
                break;
            }
            case AnswerOptionState.Matched:
            {
                var muted = ThemeTokenHelper.GetColor("TextMutedLight", "TextMutedDark", Color.FromArgb("#AFAFAF"));
                OptionBorder.BackgroundColor = ThemeTokenHelper.GetColor("SurfaceElevatedLight", "SurfaceElevatedDark", Color.FromArgb("#F7F7F7"));
                OptionBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeLabel.TextColor = muted;
                TextLabel.TextColor = muted;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
            default:
            {
                OptionBorder.BackgroundColor = canvas;
                OptionBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = new SolidColorBrush(borderDefault);
                BadgeLabel.TextColor = textPrimary;
                TextLabel.TextColor = textPrimary;
                CheckIcon.IsVisible = false;
                WrongIcon.IsVisible = false;
                StatusLabel.IsVisible = false;
                break;
            }
        }
    }
}
