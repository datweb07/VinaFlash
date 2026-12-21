namespace VinaFlash.Mobile.Components;

/// <summary>
/// Thanh tiến độ tối giản dạng pill (radius 999) với độ rộng mượt theo Progress [0..1].
/// </summary>
public partial class VfProgressBar : ContentView
{
    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(VfProgressBar), 0.0,
        propertyChanged: (b, _, _) => ((VfProgressBar)b).UpdateBar());

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(VfProgressBar), ComponentTone.Accent,
        propertyChanged: (b, _, _) => ((VfProgressBar)b).ApplyColor());

    public static readonly BindableProperty BarHeightProperty = BindableProperty.Create(
        nameof(BarHeight), typeof(double), typeof(VfProgressBar), 8.0);

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public ComponentTone Tone
    {
        get => (ComponentTone)GetValue(ToneProperty);
        set => SetValue(ToneProperty, value);
    }

    public double BarHeight
    {
        get => (double)GetValue(BarHeightProperty);
        set => SetValue(BarHeightProperty, value);
    }

    public VfProgressBar()
    {
        InitializeComponent();
        ApplyColor();
        if (Microsoft.Maui.Controls.Application.Current is not null)
        {
            Microsoft.Maui.Controls.Application.Current.RequestedThemeChanged += (_, _) => ApplyColor();
        }
    }

    private void OnTrackSizeChanged(object? sender, EventArgs e) => UpdateBar();

    private void ApplyColor()
    {
        var (_, _, border) = ThemeTokenHelper.GetTonePalette(Tone);
        FillBorder.BackgroundColor = border;
    }

    private void UpdateBar()
    {
        if (TrackBorder.Width <= 0)
        {
            return;
        }

        var clamped = Math.Clamp(Progress, 0.0, 1.0);
        FillBorder.WidthRequest = TrackBorder.Width * clamped;
    }
}
