using System.Diagnostics;
using VinaFlash.Application.Effects;
using VinaFlash.Mobile.Services.Rewards;
using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Bảng trượt từ đáy để xem thêm hoặc chọn. Kéo xuống thì bảng đi theo ngón tay: thả quá 30% chiều cao
/// hoặc vuốt nhanh thì đóng, chưa đủ thì nảy về chỗ cũ. Phím quay lại và chạm ra ngoài cũng đóng được.
/// </summary>
public sealed class VfSheetPage : VfOverlayPage
{
    private const double CloseAt = 0.3;
    private const double FlickSpeed = 0.8; // dp mỗi mili giây

    private readonly Border _sheet;
    private readonly Stopwatch _clock = new();
    private (double Y, long At) _last;
    private double _dragged;
    private double _speed;

    public VfSheetPage(string title, string? subtitle, View content)
    {
        Key = $"{title}|{subtitle}";
        Heading = new Label { Text = title, HorizontalTextAlignment = TextAlignment.Center };
        Heading.SetDynamicResource(StyleProperty, "VfTitle");
        SemanticProperties.SetHeadingLevel(Heading, SemanticHeadingLevel.Level1);
        var detail = new Label { Text = subtitle, HorizontalTextAlignment = TextAlignment.Center, IsVisible = !string.IsNullOrWhiteSpace(subtitle) };
        detail.SetDynamicResource(StyleProperty, "VfBody");

        var handle = new BoxView
        {
            WidthRequest = 48,
            HeightRequest = 5,
            CornerRadius = DesignTokens.Space4,
            Color = ThemeTokenHelper.Themed("TextMuted"),
            HorizontalOptions = LayoutOptions.Center
        };
        AutomationProperties.SetIsInAccessibleTree(handle, false);

        _sheet = new Border
        {
            VerticalOptions = LayoutOptions.End,
            HorizontalOptions = LayoutOptions.Fill,
            MaximumWidthRequest = 560,
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = new CornerRadius(DesignTokens.RadiusOverlay, DesignTokens.RadiusOverlay, 0, 0) },
            BackgroundColor = ThemeTokenHelper.Themed("SurfaceElevated"),
            Stroke = new SolidColorBrush(ThemeTokenHelper.Themed("Border")),
            Padding = new Thickness(DesignTokens.Space20, DesignTokens.Space12, DesignTokens.Space20, DesignTokens.Space24),
            // Vẽ ngoài màn hình cho tới lúc trượt lên, khỏi nháy một khung hình
            Opacity = 0,
            Content = new VerticalStackLayout
            {
                Spacing = DesignTokens.Space12,
                Children = { handle, new VerticalStackLayout { Spacing = DesignTokens.Space4, Children = { Heading, detail } }, content }
            }
        };
        // Bảng chạm đáy màn hình, chừa thêm chỗ cho thanh điều hướng ở phần đệm
        Root.SafeAreaEdges = SafeAreaEdges.None;
        Root.Add(_sheet);

        var pan = new PanGestureRecognizer();
        pan.PanUpdated += OnPan;
        _sheet.GestureRecognizers.Add(pan);
    }

    public override string Key { get; }

    protected override Label Heading { get; }

    protected override Task ShowCardAsync()
    {
        Sound(SoundEffect.SheetOpen);
        _sheet.Padding = new Thickness(_sheet.Padding.Left, _sheet.Padding.Top, _sheet.Padding.Right, DesignTokens.Space24 + NavigationBarHeight());
        double height = Math.Max(120, _sheet.Height);
        _sheet.TranslationY = Motion.Reduced ? 0 : height;
        if (Motion.Reduced) return Motion.Fade(_sheet, 1);
        _sheet.Opacity = 1;
        return Motion.SlideTo(_sheet, height, 0, MotionTokens.Standard);
    }

    protected override Task HideCardAsync()
    {
        Sound(SoundEffect.SheetClose);
        return Motion.Reduced ? Motion.Fade(_sheet, 0) : LeaveAsync();
    }

    private static void Sound(SoundEffect effect) => IPlatformApplication.Current?.Services.GetService<ISoundEffectService>()?.Play(effect);

    private Task LeaveAsync() => Motion.SlideTo(_sheet, _sheet.TranslationY, Math.Max(120, _sheet.Height), MotionTokens.Exit, Easing.CubicIn);

    private double NavigationBarHeight()
    {
#if ANDROID
        if (OperatingSystem.IsAndroidVersionAtLeast(30) && Handler?.PlatformView is Android.Views.View { RootWindowInsets: { } insets } view)
        {
            return insets.GetInsets(Android.Views.WindowInsets.Type.NavigationBars()).Bottom / (view.Resources?.DisplayMetrics?.Density ?? 1);
        }

        return 0;
#elif VF_APPLE
        return Platforms.Apple.Screen.SafeArea.Bottom;
#else
        return 0;
#endif
    }

    private void OnPan(object? sender, PanUpdatedEventArgs e)
    {
        if (IsLocked) return;
        switch (e.StatusType)
        {
            case GestureStatus.Started:
                Motion.Stop(_sheet, "slide", settle: false);
                _clock.Restart();
                _last = (0, 0);
                _dragged = _speed = 0;
                break;
            case GestureStatus.Running:
                long now = _clock.ElapsedMilliseconds;
                double y = e.TotalY;
                if (now > _last.At) _speed = (y - _last.Y) / (now - _last.At);
                _last = (y, now);
                _dragged = Math.Max(0, y);
                _sheet.TranslationY = _dragged;
                DimBy(1 - _dragged / Math.Max(1, _sheet.Height));
                break;
            default:
                if (_dragged > _sheet.Height * CloseAt || (_speed > FlickSpeed && _dragged > 12))
                {
                    _ = CloseAsync(false);
                    break;
                }

                DimBy(1);
                _ = Motion.SlideTo(_sheet, _dragged, 0, MotionTokens.Standard, Motion.Overshoot);
                _dragged = 0;
                break;
        }
    }
}
