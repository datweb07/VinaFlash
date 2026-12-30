namespace VinaFlash.Mobile.Components;

/// <summary>
/// Thanh tiến độ chuẩn VinaFlash (cao 16dp, bo góc 8dp, nền #E5E5E5/#37464F, fill xanh #58CC02 có dải sáng #91E957).
/// </summary>
public partial class VfProgressBar : ContentView
{
    public static readonly BindableProperty ProgressProperty = BindableProperty.Create(
        nameof(Progress), typeof(double), typeof(VfProgressBar), 0.0,
        propertyChanged: (b, _, _) => ((VfProgressBar)b).UpdateBar(animate: true));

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

    /// <summary>Thanh trong bài học chạy nhanh và vượt đà nhẹ, vì người học bấm tiếp rất sớm.</summary>
    public bool IsSnappy { get; set; }

    public VfProgressBar()
    {
        InitializeComponent();
        // Phần đầy trượt ra ngoài mép trái: mắt không thấy vì bị cắt, nhưng Windows vẫn cho nó nhận chuột và che nút bên cạnh
        InputTransparent = true;
        ApplyColor();
        this.OnDesignThemeChanged(ApplyColor, painted: true);
    }

    private void OnTrackSizeChanged(object? sender, EventArgs e) => UpdateBar(animate: false);

    private void ApplyColor()
    {
        Color fillColor = Tone switch
        {
            ComponentTone.Error => ThemeTokenHelper.Themed("Error"),
            ComponentTone.Warning => ThemeTokenHelper.Themed("Gold"),
            ComponentTone.Accent => ThemeTokenHelper.Themed("Secondary"),
            _ => ThemeTokenHelper.Themed("Primary")
        };

        if (FillBorder.BackgroundColor is { } old && FillBorder.IsLoaded && old != fillColor)
        {
            _ = Motion.Tint(FillBorder, "tint", old, fillColor, c => FillBorder.BackgroundColor = c, MotionTokens.Standard);
        }
        else
        {
            FillBorder.BackgroundColor = fillColor;
        }

        HighlightStrip.IsVisible = Tone is ComponentTone.Success or ComponentTone.Neutral;
    }

    /// <summary>Vệt sáng quét dọc phần đã đầy.</summary>
    public Task ShineAsync()
    {
        double end = TrackBorder.Width * Math.Clamp(Progress, 0, 1) - ShineStrip.WidthRequest;
        if (end <= 0 || Motion.Reduced) return Task.CompletedTask;
        return Motion.RunAsync(ShineStrip, "shine", MotionTokens.Progress, t =>
        {
            ShineStrip.TranslationX = end * t;
            ShineStrip.Opacity = 0.55 * Math.Sin(t * Math.PI);
        }, Easing.CubicInOut);
    }

    private double _shown = -1;

    private void UpdateBar(bool animate)
    {
        if (TrackBorder.Width <= 0)
        {
            return;
        }

        double target = Math.Clamp(Progress, 0.0, 1.0);
        if (!animate || _shown < 0)
        {
            Motion.Stop(this, "progress", settle: false);
            Show(target);
            return;
        }

        bool snap = IsSnappy && target > _shown;
        _ = Motion.Value(this, "progress", _shown, target, snap ? MotionTokens.LessonBar : MotionTokens.Progress, Show, snap ? Motion.Overshoot : Easing.CubicInOut);
    }

    private void Show(double value)
    {
        _shown = value;
        double full = TrackBorder.Width;
        double width = value > 0 ? Math.Min(full, Math.Max(20.0, full * value)) : 0.0;
        FillBorder.Opacity = value > 0 ? 1 : 0;
        FillBorder.TranslationX = width - full;
    }
}
