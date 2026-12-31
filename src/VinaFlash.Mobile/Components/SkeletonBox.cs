using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Khung xương trong lúc tải dữ liệu, có vệt sáng quét chậm từ trái sang phải.</summary>
public sealed class SkeletonBox : ContentView
{
    private const double Band = 120, Sweep = 1800;

    public static readonly BindableProperty BoxHeightProperty = BindableProperty.Create(
        nameof(BoxHeight), typeof(double), typeof(SkeletonBox), 72.0, propertyChanged: (b, _, _) => ((SkeletonBox)b).HeightRequest = ((SkeletonBox)b).BoxHeight);

    public SkeletonBox()
    {
        HeightRequest = BoxHeight;
        InputTransparent = true;
        // Vệt luôn sáng hơn nền: nền tối chỉ cần rất nhẹ
        var shine = ThemeTokenHelper.Get("OnColor");
        float glow = ThemeTokenHelper.Themed("Skeleton").GetLuminosity() > 0.5f ? 0.65f : 0.12f;
        var band = new BoxView
        {
            WidthRequest = Band,
            HorizontalOptions = LayoutOptions.Start,
            TranslationX = -Band,
            Background = new LinearGradientBrush(
            [
                new GradientStop(shine.WithAlpha(0), 0), new GradientStop(shine.WithAlpha(glow), 0.5f), new GradientStop(shine.WithAlpha(0), 1)
            ], new Point(0, 0), new Point(1, 0))
        };
        Content = new Border
        {
            Content = band,
            StrokeThickness = 0,
            BackgroundColor = ThemeTokenHelper.Themed("Skeleton"),
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard }
        };
        AutomationProperties.SetIsInAccessibleTree(this, false);
        Motion.Loop(band, "sweep", Sweep, t => band.TranslationX = -Band + (Math.Max(Width, 0) + Band) * Math.Min(1, t * 1.5), laps: 0);
    }

    /// <summary>Bo góc theo hình thật: ảnh đại diện tròn, dòng chữ bo nhẹ.</summary>
    public double Radius { set => ((Border)Content).StrokeShape = new RoundRectangle { CornerRadius = value }; }

    public double BoxHeight { get => (double)GetValue(BoxHeightProperty); set => SetValue(BoxHeightProperty, value); }
}
