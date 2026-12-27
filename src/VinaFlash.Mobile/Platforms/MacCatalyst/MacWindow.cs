using CoreGraphics;
using Foundation;
using UIKit;

namespace VinaFlash.Mobile.Platforms.MacCatalyst;

/// <summary>Cỡ nhỏ nhất và chỗ đặt cửa sổ của lần dùng trước.</summary>
internal static class MacWindow
{
    private const string FrameKey = "mac_window";

    public static void Attach(Window window)
    {
        (window.MinimumWidth, window.MinimumHeight) = (420, 640);
        window.Created += (_, _) => window.Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(50), () => Restore(window));
        window.Deactivated += (_, _) => Remember(window);
        window.Destroying += (_, _) => Remember(window);
    }

    private static UIWindowScene? Scene(Window window) => (window.Handler?.PlatformView as UIWindow)?.WindowScene;

    private static void Restore(Window window)
    {
        if (!OperatingSystem.IsMacCatalystVersionAtLeast(16) || Scene(window) is not { } scene) return;
        var frame = Preferences.Default.Get(FrameKey, string.Empty).Split('|').Select(part => double.TryParse(part, System.Globalization.CultureInfo.InvariantCulture, out double n) ? n : double.NaN).ToArray();
        if (frame.Length != 4 || frame.Any(double.IsNaN)) return;
        // Màn hình ngoài đã rút thì macOS tự kéo cửa sổ về màn hình còn lại
        scene.RequestGeometryUpdate(new UIWindowSceneGeometryPreferencesMac(new CGRect(frame[0], frame[1], Math.Max(420, frame[2]), Math.Max(640, frame[3]))),
            error => System.Diagnostics.Debug.WriteLine(error.LocalizedDescription));
    }

    private static void Remember(Window window)
    {
        if (!OperatingSystem.IsMacCatalystVersionAtLeast(16) || Scene(window)?.EffectiveGeometry.SystemFrame is not { } frame || frame.IsEmpty) return;
        Preferences.Default.Set(FrameKey, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{frame.X}|{frame.Y}|{frame.Width}|{frame.Height}"));
    }
}
