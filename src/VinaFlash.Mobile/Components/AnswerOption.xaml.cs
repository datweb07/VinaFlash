using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ô lựa chọn đáp án hỗ trợ 4 trạng thái: Default / Selected / Correct / Wrong.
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
        var textPrimary = ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#202124"));
        var textSecondary = ThemeTokenHelper.GetColor("TextSecondaryLight", "TextSecondaryDark", Color.FromArgb("#5F6368"));

        switch (State)
        {
            case AnswerOptionState.Selected:
            {
                var (bg, fg, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Accent);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = border;
                BadgeBorder.BackgroundColor = border;
                BadgeBorder.Stroke = border;
                BadgeLabel.TextColor = ThemeTokenHelper.GetColor("OnPrimaryLight", "OnPrimaryDark", Colors.White);
                TextLabel.TextColor = fg;
                StatusLabel.IsVisible = false;
                break;
            }
            case AnswerOptionState.Correct:
            {
                var (bg, fg, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Success);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = border;
                BadgeBorder.BackgroundColor = border;
                BadgeBorder.Stroke = border;
                BadgeLabel.TextColor = Colors.White;
                TextLabel.TextColor = fg;
                StatusLabel.Text = "✓";
                StatusLabel.TextColor = fg;
                StatusLabel.IsVisible = true;
                break;
            }
            case AnswerOptionState.Wrong:
            {
                var (bg, fg, border) = ThemeTokenHelper.GetTonePalette(ComponentTone.Error);
                OptionBorder.BackgroundColor = bg;
                OptionBorder.Stroke = border;
                BadgeBorder.BackgroundColor = border;
                BadgeBorder.Stroke = border;
                BadgeLabel.TextColor = Colors.White;
                TextLabel.TextColor = fg;
                StatusLabel.Text = "✕";
                StatusLabel.TextColor = fg;
                StatusLabel.IsVisible = true;
                break;
            }
            default:
            {
                var surface = ThemeTokenHelper.GetColor("CanvasLight", "CanvasDark", Colors.White);
                var border = ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#DADCE0"));
                OptionBorder.BackgroundColor = surface;
                OptionBorder.Stroke = border;
                BadgeBorder.BackgroundColor = Colors.Transparent;
                BadgeBorder.Stroke = border;
                BadgeLabel.TextColor = textSecondary;
                TextLabel.TextColor = textPrimary;
                StatusLabel.IsVisible = false;
                break;
            }
        }
    }
}
