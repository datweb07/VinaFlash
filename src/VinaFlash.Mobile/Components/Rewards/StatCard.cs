using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>
/// Một con số thành tích. Diễn: số hiện trần thật to và đếm lên, thu nhỏ lại, rồi khung màu đóng quanh nó cùng một vầng sáng và một nốt chuông.
/// </summary>
internal sealed class StatCard : Grid
{
    private const double Big = 1.65;

    private readonly Grid _frame;
    private readonly Border _halo;
    private readonly Func<int, string> _format;

    public StatCard(string title, ComponentTone tone, Func<int, string> format)
    {
        _format = format;
        RowDefinitions = [new(GridLength.Auto), new(GridLength.Auto)];
        var (face, _, onFace) = ThemeTokenHelper.GetFilledButtonPalette(tone);

        var caption = new Label { Text = title, HorizontalTextAlignment = TextAlignment.Center, Margin = new Thickness(DesignTokens.Space4, 6, DesignTokens.Space4, 6) };
        caption.SetDynamicResource(StyleProperty, "VfCaption");
        caption.FontFamily = "NunitoExtraBold";
        caption.TextColor = onFace;

        // Số đã to sẵn và ô thì hẹp: phóng thêm theo cỡ chữ của máy là chạm viền
        Value = new Label { FontAutoScalingEnabled = false, HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center, LineBreakMode = LineBreakMode.NoWrap, Margin = new Thickness(0, DesignTokens.Space12), InputTransparent = true };
        Value.SetDynamicResource(StyleProperty, "VfTitle");
        Value.TextColor = ThemeTokenHelper.GetTonePalette(tone).Foreground;

        var shell = Plate(face, DesignTokens.RadiusCard);
        var plate = Plate(ThemeTokenHelper.Themed("Canvas"), DesignTokens.RadiusSmall);
        plate.Margin = new Thickness(3, 0, 3, 3);
        _halo = Plate(face, DesignTokens.RadiusCard);
        _halo.Opacity = 0;

        _frame = new Grid { RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        _frame.Add(shell);
        Grid.SetRowSpan(shell, 2);
        _frame.Add(caption);
        _frame.Add(plate, 0, 1);

        Add(_halo);
        Add(_frame);
        this.Add(Value, 0, 1);
        // Hàng trên cao bằng dòng tên để con số nằm đúng giữa phần trắng của khung
        var spacer = new Label { Text = title, Margin = caption.Margin, Opacity = 0, InputTransparent = true, HorizontalTextAlignment = TextAlignment.Center };
        spacer.SetDynamicResource(StyleProperty, "VfCaption");
        spacer.FontFamily = caption.FontFamily;
        AutomationProperties.SetIsInAccessibleTree(spacer, false);
        Add(spacer);
        Grid.SetRowSpan(_halo, 2);
        Grid.SetRowSpan(_frame, 2);
    }

    public Label Value { get; }

    private static Border Plate(Color color, double radius) => new()
    {
        BackgroundColor = color, StrokeThickness = 0, StrokeShape = new RoundRectangle { CornerRadius = radius }
    };

    /// <param name="target">Con số cuối.</param>
    /// <param name="tick">Mỗi lần con số nhảy.</param>
    /// <param name="framed">Lúc khung đóng lại.</param>
    /// <param name="skip">Chạm để tua.</param>
    public async Task PlayAsync(int target, Action tick, Action framed, CancellationToken skip)
    {
        if (Motion.Reduced || skip.IsCancellationRequested)
        {
            Value.Text = _format(target);
            await Motion.Fade(this, 1);
            return;
        }

        Value.Text = _format(0);
        Value.Scale = 0.5;
        _frame.Opacity = 0;
        Opacity = 1;
        var pop = Motion.RunAsync(Value, "pop", MotionTokens.Standard, t =>
        {
            Value.Scale = 0.5 + (Big - 0.5) * Motion.Overshoot.Ease(t);
            Value.Opacity = Math.Min(1, t * 3);
        }, Easing.Linear, skip);
        await Task.WhenAll(pop, Motion.CountUp(Value, 0, target, _format, MotionTokens.Emphasis, tick, skip));

        framed();
        if (!skip.IsCancellationRequested) _ = Twinkle.PlayAsync(this, Twinkle.Corners);
        await Motion.RunAsync(this, "frame", MotionTokens.Emphasis, t =>
        {
            double snap = Math.Min(1, t * 2);
            Value.Scale = 1 + (Big - 1) * (1 - Easing.CubicIn.Ease(snap));
            _frame.Opacity = Math.Min(1, t * 4);
            _frame.Scale = Motion.Keys(t, (0, 1.22), (0.5, 0.97), (1, 1));
            _halo.Opacity = t < 0.4 ? 0 : 0.55 * (1 - t) / 0.6;
            _halo.Scale = 1 + 0.24 * t;
        }, Easing.Linear, skip);
    }
}
