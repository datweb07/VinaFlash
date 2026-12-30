namespace VinaFlash.Mobile.Components;

public partial class StatTile : ContentView
{
    public static readonly BindableProperty LabelProperty = BindableProperty.Create(
        nameof(Label), typeof(string), typeof(StatTile), string.Empty);

    public static readonly BindableProperty ValueProperty = BindableProperty.Create(
        nameof(Value), typeof(string), typeof(StatTile), "0");

    public static readonly BindableProperty SubtitleProperty = BindableProperty.Create(
        nameof(Subtitle), typeof(string), typeof(StatTile), string.Empty);

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(StatTile), ComponentTone.Neutral,
        propertyChanged: (b, _, _) => ((StatTile)b).ApplyTone());

    public string Label
    {
        get => (string)GetValue(LabelProperty);
        set => SetValue(LabelProperty, value);
    }

    public string Value
    {
        get => (string)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public string Subtitle
    {
        get => (string)GetValue(SubtitleProperty);
        set => SetValue(SubtitleProperty, value);
    }

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public StatTile()
    {
        InitializeComponent();
        ApplyTone();
        this.OnDesignThemeChanged(ApplyTone, painted: true);
    }

    private void ApplyTone()
    {
        ValueLabel.TextColor = Tone switch
        {
            ComponentTone.Accent => ThemeTokenHelper.Themed("Gold"),
            ComponentTone.Success => ThemeTokenHelper.Themed("Primary"),
            ComponentTone.Warning => ThemeTokenHelper.Themed("Warning"),
            ComponentTone.Error => ThemeTokenHelper.Themed("Error"),
            _ => ThemeTokenHelper.Themed("TextPrimary")
        };
    }
}
