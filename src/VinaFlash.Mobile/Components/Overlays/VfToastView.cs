using Microsoft.Maui.Controls.Shapes;
using Microsoft.Maui.Platform;
using ContentView = Microsoft.Maui.Controls.ContentView;

namespace VinaFlash.Mobile.Components;

public enum ToastTone { Success, Info, Error }

/// <summary>
/// Thông báo ngắn trượt từ trên xuống, tự ẩn, vuốt lên hoặc sang ngang để bỏ. Nằm trên mọi trang kể cả hộp thoại
/// và không chặn thao tác ở phần còn lại của màn hình.
/// </summary>
internal sealed class VfToastView : ContentView
{
    private const string CheckIcon = "M9,16.17L4.83,12L3.41,13.41L9,19L21,7L19.59,5.59L9,16.17Z";
    private const string InfoIcon = "M13,9H11V7H13M13,17H11V11H13M12,2A10,10 0 0,0 2,12A10,10 0 0,0 12,22A10,10 0 0,0 22,12A10,10 0 0,0 12,2Z";

    private readonly Border _card;
    private bool _closing;

    private VfToastView(string message, ToastTone tone)
    {
        VerticalOptions = LayoutOptions.Start;
        Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space8);
        var (background, foreground, border) = ThemeTokenHelper.GetTonePalette(tone switch
        {
            ToastTone.Success => ComponentTone.Success,
            ToastTone.Error => ComponentTone.Error,
            _ => ComponentTone.Accent
        });
        var text = new Label { Text = message, TextColor = foreground, VerticalOptions = LayoutOptions.Center, MaxLines = 3 };
        text.SetDynamicResource(StyleProperty, "VfBody");
        text.TextColor = foreground;
        var row = new Grid { ColumnDefinitions = [new(GridLength.Auto), new(GridLength.Star)], ColumnSpacing = DesignTokens.Space12 };
        row.Add(new Microsoft.Maui.Controls.Shapes.Path
        {
            Data = (Geometry?)new PathGeometryConverter().ConvertFromInvariantString(tone == ToastTone.Success ? CheckIcon : InfoIcon),
            Fill = new SolidColorBrush(border),
            Aspect = Stretch.Uniform,
            WidthRequest = 20,
            HeightRequest = 20,
            VerticalOptions = LayoutOptions.Center
        });
        row.Add(text, 1);
        _card = new Border
        {
            Content = row,
            BackgroundColor = background,
            Stroke = new SolidColorBrush(border),
            StrokeThickness = DesignTokens.SizeBorder,
            StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusCard },
            Padding = new Thickness(DesignTokens.Space16, DesignTokens.Space12),
            MaximumWidthRequest = 480,
            Opacity = 0
        };
        Content = _card;

        foreach (var direction in new[] { SwipeDirection.Up, SwipeDirection.Left, SwipeDirection.Right })
        {
            var swipe = new SwipeGestureRecognizer { Direction = direction };
            swipe.Swiped += (_, _) => _ = DismissAsync();
            GestureRecognizers.Add(swipe);
        }
    }

    public event Action? Dismissed;

    /// <summary>Hiện trên trang đang ở trên cùng. Trả null nếu trang chưa lên hình.</summary>
    public static VfToastView? Show(Page page, string message, ToastTone tone)
    {
        if (page.Handler?.MauiContext is not { } context) return null;
        var toast = new VfToastView(message, tone);
        page.AddLogicalChild(toast);
#if ANDROID
        if ((page.Handler.PlatformView as Android.Views.View)?.RootView is not Android.Views.ViewGroup root) return null;
        int top = 0;
        if (OperatingSystem.IsAndroidVersionAtLeast(30))
        {
            top = root.RootWindowInsets?.GetInsets(Android.Views.WindowInsets.Type.SystemBars()).Top ?? 0;
        }

        var native = toast.ToPlatform(context);
        root.AddView(native, new Android.Widget.FrameLayout.LayoutParams(
            Android.Views.ViewGroup.LayoutParams.MatchParent, Android.Views.ViewGroup.LayoutParams.WrapContent,
            Android.Views.GravityFlags.Top) { TopMargin = top });
        toast.Dismissed += () => root.RemoveView(native);
#elif WINDOWS
        if ((page.Handler.PlatformView as Microsoft.UI.Xaml.FrameworkElement)?.XamlRoot?.Content is not Microsoft.UI.Xaml.Controls.Panel root) return null;
        var native = toast.ToPlatform(context);
        native.VerticalAlignment = Microsoft.UI.Xaml.VerticalAlignment.Top;
        root.Children.Add(native);
        toast.Dismissed += () => root.Children.Remove(native);
#elif VF_APPLE
        if ((page.Handler.PlatformView as UIKit.UIView)?.Window is not { } root) return null;
        var native = toast.ToPlatform(context);
        double top = root.SafeAreaInsets.Top, width = root.Bounds.Width;
        double height = ((IView)toast).Measure(width, double.PositiveInfinity).Height;
        native.Frame = new CoreGraphics.CGRect(0, top, width, height);
        native.AutoresizingMask = UIKit.UIViewAutoresizing.FlexibleWidth;
        root.AddSubview(native);
        toast.Dismissed += native.RemoveFromSuperview;
#endif
        toast.Dismissed += () => page.RemoveLogicalChild(toast);
        toast.Loaded += (_, _) => Safely.Run(() => toast.RunAsync());
        SemanticScreenReader.Default.Announce(message);
        return toast;
    }

    private async Task RunAsync()
    {
        if (Motion.Reduced)
        {
            await Motion.Fade(_card, 1);
        }
        else
        {
            _card.Opacity = 1;
            await Motion.SlideTo(_card, -120, 0, MotionTokens.Standard);
        }

        await Task.Delay(TimeSpan.FromMilliseconds(MotionTokens.Toast));
        await DismissAsync();
    }

    public async Task DismissAsync()
    {
        if (_closing) return;
        _closing = true;
        if (!Motion.Reduced) _ = Motion.SlideTo(_card, _card.TranslationY, -120, MotionTokens.Exit, Easing.CubicIn);
        await Motion.Fade(_card, 0, MotionTokens.Exit);
        Dismissed?.Invoke();
    }
}
