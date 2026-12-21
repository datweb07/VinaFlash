namespace VinaFlash.Mobile.Components;

/// <summary>
/// Thanh tiến độ chuẩn VinaFlash (cao 16dp, bo góc 8dp, nền #E5E5E5/#37464F, fill xanh #58CC02 có dải sáng #91E957).
/// </summary>
public partial class VfProgressBar : ContentView
{
    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(VfProgressBar), 0.0,
        propertyChanged: (b, _, _) => ((VfProgressBar)b).UpdateBar());

    public static readonly BindableProperty ToneProperty = BindableProperty.Create(
        nameof(Tone), typeof(ComponentTone), typeof(VfProgressBar), ComponentTone.Success,
        propertyChanged: (b, _, _) => ((VfProgressBar)b).ApplyColor());

    public static readonly BindableProperty BarHeightProperty = BindableProperty.Create(
        nameof(BarHeight), typeof(double), typeof(VfProgressBar), 16.0);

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
        // Mặc định & Accent dùng xanh lục #58CC02 chuẩn VinaFlash ProgressBar; các tone đặc biệt giữ màu tương ứng
        Color fillColor = Tone switch
        {
            ComponentTone.Error => ThemeTokenHelper.GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B")),
            ComponentTone.Warning => ThemeTokenHelper.GetColor("WarningLight", "WarningDark", Color.FromArgb("#FF9600")),
            _ => ThemeTokenHelper.GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#58CC02"))
        };

        FillBorder.BackgroundColor = fillColor;
        HighlightStrip.IsVisible = Tone is ComponentTone.Success or ComponentTone.Accent or ComponentTone.Neutral;
    }

    private void UpdateBar()
    {
        if (TrackBorder.Width <= 0)
        {
            return;
        }

        var clamped = Math.Clamp(Progress, 0.0, 1.0);
        double targetWidth = clamped > 0 ? Math.Max(20.0, TrackBorder.Width * clamped) : 0.0;
        FillBorder.WidthRequest = Math.Min(TrackBorder.Width, targetWidth);
    }
}
