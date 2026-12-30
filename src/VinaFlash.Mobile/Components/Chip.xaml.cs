namespace VinaFlash.Mobile.Components;

public partial class Chip : ContentView
{
    public static readonly BindableProperty TextProperty = BindableProperty.Create(
        nameof(Text), typeof(string), typeof(Chip), string.Empty);

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(Chip), ComponentTone.Neutral,
        propertyChanged: (b, _, _) => ((Chip)b).ApplyTone());

    public string Text
    {
        get => (string)GetValue(TextProperty);
        set => SetValue(TextProperty, value);
    }

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public Chip()
    {
        InitializeComponent();
        ApplyTone();
        this.OnDesignThemeChanged(ApplyTone, painted: true);
    }

    private void ApplyTone()
    {
        var (bg, fg, border) = ThemeTokenHelper.GetTonePalette(Tone);
        ChipBorder.BackgroundColor = bg;
        ChipBorder.Stroke = new SolidColorBrush(border);
        ChipLabel.TextColor = fg;
    }
}
