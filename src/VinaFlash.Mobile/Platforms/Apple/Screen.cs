using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Cửa sổ và vùng an toàn của app.</summary>
internal static class Screen
{
    public static UIWindow? Window =>
        Microsoft.Maui.Controls.Application.Current?.Windows.FirstOrDefault()?.Handler?.PlatformView as UIWindow;

    /// <summary>Tai thỏ, Dynamic Island ở trên; thanh cử chỉ ở dưới.</summary>
    public static UIEdgeInsets SafeArea => Window?.SafeAreaInsets ?? UIEdgeInsets.Zero;

    /// <summary>Đổi sáng tối cho cả cửa sổ. MAUI chỉ đổi phần trang, để lại thanh tiêu đề trên máy Mac chữ đen trên nền tối.</summary>
    public static void FollowTheme()
    {
        if (Window is not { } window) return;
        window.OverrideUserInterfaceStyle = Microsoft.Maui.Controls.Application.Current?.UserAppTheme switch
        {
            AppTheme.Dark => UIUserInterfaceStyle.Dark,
            AppTheme.Light => UIUserInterfaceStyle.Light,
            _ => UIUserInterfaceStyle.Unspecified
        };
    }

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
