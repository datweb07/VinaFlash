using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Cửa sổ và vùng an toàn của app.</summary>
internal static class Screen
{
    public static UIWindow? Window =>
        Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as UIWindow;

    /// <summary>Tai thỏ, Dynamic Island ở trên; thanh cử chỉ ở dưới.</summary>
    public static UIEdgeInsets SafeArea => Window?.SafeAreaInsets ?? UIEdgeInsets.Zero;

    /// <summary>Khung của <paramref name="view"/> trong cửa sổ, tính cả chỗ đã cuộn.</summary>
    public static Rect? Place(VisualElement view)
    {
        if (view.Handler?.PlatformView is not UIView { Window: { } window } native) return null;
        var frame = native.ConvertRectToView(native.Bounds, window);
        return new Rect(frame.X, frame.Y, frame.Width, frame.Height);
    }

    public static bool IsVisible(VisualElement view) =>
        view.Handler?.PlatformView is not UIView { Window: { } window } native || native.ConvertRectToView(native.Bounds, window).IntersectsWith(window.Bounds);
}
