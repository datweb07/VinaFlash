using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Vệt sáng chéo lướt qua một mặt phẳng: một dải rộng và một dải mảnh theo sau. Không nhận chạm.</summary>
public sealed class GlossLayer : Grid
{
    private const double Reach = 72; // đủ để cả hai dải nằm ngoài mép lúc đầu và lúc cuối

    private readonly HorizontalStackLayout _beam;

    public GlossLayer() : this(DesignTokens.RadiusCard)
    {
    }

    public GlossLayer(double radius)
    {
        InputTransparent = true;
        CascadeInputTransparent = true;
        // Khung viền không cắt được phần đang xoay nằm ngoài nó, phải tự cắt theo góc bo
        SizeChanged += (_, _) => Clip = Width > 0 && Height > 0 ? new RoundRectangleGeometry(radius, new Rect(0, 0, Width, Height)) : null;
        Opacity = 0;
        AutomationProperties.SetIsInAccessibleTree(this, false);
        // Kéo cao bằng phép phóng vì phép phóng không làm trang phải xếp lại chỗ
        _beam = new HorizontalStackLayout
        {
            Spacing = DesignTokens.Space8, Rotation = 22, ScaleY = 2.4, HorizontalOptions = LayoutOptions.Start,
            Children = { Strip(26, 0.5), Strip(8, 0.35) }
        };
        Add(_beam);
    }

    public Task SweepAsync(double milliseconds = MotionTokens.Progress) =>
        Motion.RunAsync(this, "gloss", milliseconds, Show, Easing.CubicInOut);

    /// <summary>Lướt vài lần khi nút vừa hiện để mời chạm, rồi thôi: nhấp nháy mãi vừa rối vừa tốn pin.</summary>
    public void Repeat(double every = 2600, int laps = 2) => Motion.Loop(this, "gloss", every, t => Show(Math.Min(1, t * every / 700)), laps: laps);

    private void Show(double t)
    {
        bool visible = t is > 0 and < 1 && Width > 0;
        Opacity = visible ? 1 : 0;
        if (visible) _beam.TranslationX = -Reach + (Width + 2 * Reach) * t;
    }

    private static BoxView Strip(double width, double opacity) => new()
    {
        WidthRequest = width, Opacity = opacity, Color = ThemeTokenHelper.Get("OnColor"), VerticalOptions = LayoutOptions.Fill
    };
}
