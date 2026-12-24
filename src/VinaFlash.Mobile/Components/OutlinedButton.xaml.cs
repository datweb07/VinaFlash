using System.Windows.Input;

namespace VinaFlash.Mobile.Components;

public partial class OutlinedButton : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(OutlinedButton), string.Empty);

    public static readonly BindableProperty IconSourceProperty = BindableProperty.Create(
        nameof(IconSource), typeof(ImageSource), typeof(OutlinedButton));

    public ImageSource? IconSource
    {
        get => (ImageSource?)GetValue(IconSourceProperty);
        set => SetValue(IconSourceProperty, value);
    }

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

    public event EventHandler? Clicked;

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
        InnerButton.Clicked += (_, _) => Clicked?.Invoke(this, EventArgs.Empty);
        ApplyAppearance();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += OnThemeChanged;
        }
    }

    private void OnThemeChanged(object? sender, AppThemeChangedEventArgs e) => ApplyAppearance();

    private void OnButtonPressed(object? sender, EventArgs e)
    {
        if (!IsTextOnly)
        {
            InnerButton.TranslationY = IsCompact ? 2 : 4;
        }
    }

    private void OnButtonReleased(object? sender, EventArgs e)
    {
        InnerButton.TranslationY = 0;
    }

    private void ApplyAppearance()
    {
        var canvas = ThemeTokenHelper.GetColor("CanvasLight", "CanvasDark", Colors.White);
        var defaultBorder = ThemeTokenHelper.GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"));
        var secondaryText = ThemeTokenHelper.GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D"));

        var (softBg, fg, toneBorder) = ThemeTokenHelper.GetTonePalette(Tone);

        if (Tone == ComponentTone.Neutral)
        {
            fg = secondaryText;
            toneBorder = defaultBorder;
        }

        int depth = IsTextOnly ? 0 : (IsCompact ? 2 : 4);
        double faceHeight = IsCompact ? 38 : 50;
        int radius = IsCompact ? 14 : 16;

        OuterGrid.HeightRequest = faceHeight + depth;
        InnerButton.HeightRequest = faceHeight;
        InnerButton.CornerRadius = radius;
        InnerButton.FontSize = IsCompact ? 13 : 15;
        InnerButton.CharacterSpacing = IsCompact ? 0.2 : 0.8;
        InnerButton.Padding = IsCompact ? new Thickness(12, 0) : new Thickness(18, 0);

        InnerButton.TextColor = fg;
        InnerButton.BackgroundColor = IsTextOnly
            ? Colors.Transparent
            : (Tone == ComponentTone.Neutral ? canvas : (IsCompact ? softBg : canvas));
        InnerButton.BorderColor = IsTextOnly ? Colors.Transparent : toneBorder;
        InnerButton.BorderWidth = IsTextOnly ? 0 : 2;

        ShadowLayer.IsVisible = !IsTextOnly;
        ShadowLayer.HeightRequest = faceHeight;
        ShadowLayer.BackgroundColor = toneBorder;
        ShadowLayer.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = new CornerRadius(radius) };
    }
}
