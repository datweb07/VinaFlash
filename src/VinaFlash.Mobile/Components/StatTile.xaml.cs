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
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyTone();
        }
    }

    private void ApplyTone()
    {
        ValueLabel.TextColor = Tone switch
        {
            ComponentTone.Accent => ThemeTokenHelper.GetColor("GoldLight", "GoldDark", Color.FromArgb("#FFC800")),
            ComponentTone.Success => ThemeTokenHelper.GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#58CC02")),
            ComponentTone.Warning => ThemeTokenHelper.GetColor("WarningLight", "WarningDark", Color.FromArgb("#FF9600")),
            ComponentTone.Error => ThemeTokenHelper.GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B")),
            _ => ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B"))
        };
    }
}
