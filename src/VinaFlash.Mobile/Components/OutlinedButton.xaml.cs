using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

public partial class OutlinedButton : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(OutlinedButton), string.Empty);

    public static readonly BindableProperty CommandProperty = BindableProperty.Create(
        nameof(Command), typeof(ICommand), typeof(OutlinedButton));

    public static readonly BindableProperty CommandParameterProperty = BindableProperty.Create(
        nameof(CommandParameter), typeof(object), typeof(OutlinedButton));

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(OutlinedButton), ComponentTone.Neutral,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public static readonly BindableProperty IsTextOnlyProperty = BindableProperty.Create(
        nameof(IsTextOnly), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public static readonly BindableProperty IsCompactProperty = BindableProperty.Create(
        nameof(IsCompact), typeof(bool), typeof(OutlinedButton), false,
        propertyChanged: (b, _, _) => ((OutlinedButton)b).ApplyAppearance());

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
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

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public bool IsTextOnly
    {
        get => (bool)GetValue(IsTextOnlyProperty);
        set => SetValue(IsTextOnlyProperty, value);
    }

    public bool IsCompact
    {
        get => (bool)GetValue(IsCompactProperty);
        set => SetValue(IsCompactProperty, value);
    }

    public OutlinedButton()
    {
        InitializeComponent();
        ApplyAppearance();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += OnThemeChanged;
        }
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => ApplyAppearance();

    private void ApplyAppearance()
    {
        var (_, fg, border) = ThemeTokenHelper.GetTonePalette(Tone);
        if (Tone == ComponentTone.Neutral)
        {
            fg = ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#202124"));
        }

        InnerButton.TextColor = fg;
        InnerButton.BorderColor = IsTextOnly ? Colors.Transparent : border;
        InnerButton.BorderWidth = IsTextOnly ? 0 : 1;
        InnerButton.HeightRequest = IsCompact ? 34 : 44;
        InnerButton.FontSize = IsCompact ? 12 : 14;
        InnerButton.Padding = IsCompact ? new Thickness(12, 0) : new Thickness(16, 0);
    }
}
