using Microsoft.Maui.Controls.Shapes;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Lớp ăn mừng chuỗi câu đúng, phủ lên bài học nhưng không nhận chạm nên không làm chậm nút đi tiếp.
/// Dưới 0,9 giây; mọi thứ chỉ dựng khi lần đầu cần tới.
/// </summary>
public sealed class ComboLayer : Grid
{
    private const double Peek = 118;

    private readonly Label _text = new();
    private readonly Border _chip;
    private readonly SparkBurst _burst = new();
    private readonly GraphicsView _sparks;
    private readonly Label _count = new();
    private Border? _glow;
    private FlashyView? _flashy;

    public ComboLayer()
    {
        InputTransparent = true;
        CascadeInputTransparent = true;
        _text.SetDynamicResource(StyleProperty, "VfHeading");
        _text.TextColor = ThemeTokenHelper.Get("OnColor");
        _chip = new Border
        {
            Content = _text,
            Opacity = 0,
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusRound },
            BackgroundColor = ThemeTokenHelper.Get("WarningLight"),
            Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space4),
            HorizontalOptions = LayoutOptions.Center,
            VerticalOptions = LayoutOptions.Start,
            Margin = new Thickness(0, 60, 0, 0)
        };
        AutomationProperties.SetIsInAccessibleTree(_text, false);
        // Dựng sẵn: khung vẽ mới thêm vào chưa kịp có kích thước thì lượt đầu không thấy tia lửa
        _burst.Halve();
        _sparks = new GraphicsView { Drawable = _burst, HeightRequest = 280, VerticalOptions = LayoutOptions.Start, Margin = new Thickness(0, -106, 0, 0) };
        // Số câu liền nằm trong khe giữa mép trên và thanh tiến độ, còn đúng thì còn đứng đó
        _count.SetDynamicResource(StyleProperty, "VfLabel");
        _count.FontFamily = "NunitoExtraBold";
        _count.HorizontalOptions = LayoutOptions.Center;
        _count.VerticalOptions = LayoutOptions.Start;
        _count.Margin = new Thickness(0, 3, 0, 0);
        _count.Opacity = 0;
        AutomationProperties.SetIsInAccessibleTree(_count, false);
        Add(_count);
        Add(_sparks);
        Add(_chip);
    }

    public async Task ShowAsync(ComboStep step)
    {
        _ = CountAsync(step.Count);
        if (step.Moment is ComboMoment.None or ComboMoment.Broken) return;
        _text.Text = string.Format(AppStrings.CauLienFormat, step.Count);
        SemanticScreenReader.Default.Announce(_text.Text);
        var all = new List<Task> { ChipAsync() };
        if (!Motion.Reduced)
        {
            all.Add(SparksAsync());
            if (step.Moment == ComboMoment.Five) all.Add(PeekAsync());
            if (step.Moment == ComboMoment.Ten) all.AddRange([GlowAsync(), FlyAsync()]);
        }

        await Task.WhenAll(all);
    }

    private Task CountAsync(int count)
    {
        if (count < 2) return _count.Opacity > 0 ? Motion.Fade(_count, 0) : Task.CompletedTask;
        string text = string.Format(AppStrings.LienCauFormat, count);
        if (_count.Text == text && _count.Opacity > 0) return Task.CompletedTask;
        _count.Text = text;
        _count.TextColor = ThemeTokenHelper.Themed(count >= AnswerComboTracker.HotFrom ? "WarningText" : "SecondaryText");
        return Motion.PopIn(_count, 0.5);
    }

    private async Task ChipAsync()
    {
        await Motion.PopIn(_chip);
        await Task.Delay(Motion.Reduced ? 700 : 280);
        await Motion.Fade(_chip, 0, MotionTokens.Exit);
    }

    /// <summary>Tia lửa bật ra từ thanh tiến độ.</summary>
    private Task SparksAsync() => Motion.RunAsync(_sparks, "burst", 700, t =>
    {
        _burst.Progress = t;
        _sparks.Invalidate();
    }, Easing.Linear);

    private FlashyView Flashy()
    {
        if (_flashy is null) Add(_flashy = new FlashyView(Peek, FlashyMood.Fly) { VerticalOptions = LayoutOptions.Start });
        _flashy.IsVisible = true;
        return _flashy;
    }

    /// <summary>Flashy thò từ mép phải, vỗ cánh rồi rút.</summary>
    private async Task PeekAsync()
    {
        var flashy = Flashy();
        flashy.HorizontalOptions = LayoutOptions.End;
        flashy.Margin = new Thickness(0, 72, 0, 0);
        flashy.TranslationY = 0;
        await Motion.RunAsync(flashy, "peek", 880, t =>
        {
            flashy.TranslationX = Motion.Keys(t, (0, Peek * 1.3), (0.28, 26), (0.38, 34), (0.72, 34), (1, Peek * 1.3));
            flashy.Rotation = Motion.Keys(t, (0, 0), (0.3, -16), (0.72, -16), (1, 0));
        }, Easing.Linear);
        flashy.IsVisible = false;
    }

    private async Task FlyAsync()
    {
        var flashy = Flashy();
        flashy.HorizontalOptions = LayoutOptions.Start;
        flashy.Margin = new Thickness(0, 96, 0, 0);
        flashy.Rotation = 6;
        double from = -Peek * 1.4, to = Math.Max(Width, 320) + Peek * 0.4;
        await Motion.RunAsync(flashy, "peek", 900, t =>
        {
            flashy.TranslationX = from + (to - from) * t;
            flashy.TranslationY = -34 * Math.Sin(t * Math.PI);
        }, Easing.SinInOut);
        flashy.IsVisible = false;
    }

    private Task GlowAsync()
    {
        if (_glow is null)
        {
            _glow = new Border
            {
                StrokeThickness = 8,
                Stroke = new LinearGradientBrush([new GradientStop(ThemeTokenHelper.Get("GoldLight"), 0), new GradientStop(ThemeTokenHelper.Get("WarningLight"), 0.5f), new GradientStop(ThemeTokenHelper.Get("GoldLight"), 1)], new Point(0, 0), new Point(1, 1)),
                StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusOverlay },
                BackgroundColor = Colors.Transparent,
                Opacity = 0
            };
            Insert(0, _glow);
        }

        return Motion.RunAsync(_glow, "glow", 900, t => _glow.Opacity = Motion.Keys(t, (0, 0), (0.22, 1), (0.45, 0.55), (0.65, 0.95), (1, 0)), Easing.Linear);
    }
}
