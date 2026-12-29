using System.Runtime.InteropServices;
using Microsoft.Windows.AppLifecycle;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Cửa sổ chính trên Windows: mỗi lúc chỉ một bản đang chạy, không co nhỏ tới mức mất nút, đóng là biến mất ngay.
/// </summary>
internal static class MainWindow
{
    // Laptop 1366×768 phóng 150% chỉ còn cao 512 đơn vị, trừ thanh tác vụ
    private const double MinWidth = 420, MinHeight = 440;

    private static nint _handle;

    /// <summary>
    /// true khi đã có một bản đang chạy: bản đó được đưa lên trước, bản này phải thoát. Hai bản cùng chạy sẽ cùng ghi
    /// một tệp dữ liệu và tranh nhau phím tắt. Windows tự nhả khóa khi tiến trình giữ nó bị tắt ngang.
    /// </summary>
    public static bool AnotherIsRunning()
    {
        try
        {
            var first = AppInstance.FindOrRegisterForKey("main");
            if (first.IsCurrent)
            {
                first.Activated += (_, _) => Show();
                return false;
            }

            AllowSetForegroundWindow((int)first.ProcessId);
            var args = AppInstance.GetCurrent().GetActivatedEventArgs();
            // Chờ ở luồng khác: luồng giao diện không được đứng đợi lời gọi COM của chính nó
            Task.Run(async () => await first.RedirectActivationToAsync(args)).Wait(TimeSpan.FromSeconds(5));
            return true;
        }
        catch (Exception ex) when (ex is COMException or AggregateException)
        {
            // Không hỏi được Windows thì cứ mở như thường, còn hơn không mở được app
            System.Diagnostics.Debug.WriteLine(ex.Message);
            return false;
        }
    }

    public static void Attach(Window window)
    {
        (window.MinimumWidth, window.MinimumHeight) = (MinWidth, MinHeight);
        window.Created += (_, _) =>
        {
            if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
            _handle = WinRT.Interop.WindowNative.GetWindowHandle(native);
            bool closed = false;
            native.Closed += (_, _) => closed = true;
            // Ẩn ngay khi bấm đóng, trước khi MAUI gỡ cửa sổ. Ẩn muộn hơn thì cửa sổ mất tiêu điểm hai lần và MAUI ném lỗi, app thoát như bị văng
            native.AppWindow.Closing += (sender, _) =>
            {
                closed = true;
                Speech.Microphone.CloseAny();
                sender.Hide();
            };
            // MAUI tô lại tên app theo màu của Windows mỗi lần cửa sổ được chọn, nên phải tô sau nó
            native.Activated += (_, _) => Refresh();
            Microsoft.Maui.Controls.Application.Current!.RequestedThemeChanged += (_, _) => Refresh();

            // Ẩn cửa sổ cũng kích sự kiện trên. Đụng vào cửa sổ đã đóng là Windows cho app thoát như bị văng
            void Refresh() => native.DispatcherQueue?.TryEnqueue(() =>
            {
                if (closed) return;
                PaintTitle(native);
                WarmSpeaker(native);
            });
        };
    }

    private static Microsoft.UI.Xaml.UIElement? _warmed;
    private static long _warmedAt;

    /// <summary>
    /// Loa đã nghỉ thì mất đến 0,7 giây mới dậy, tiếng đầu tiên sẽ muộn hơn hình. Chuột nhúc nhích hay phím bấm là người học
    /// sắp làm gì đó, nên đánh thức loa từ lúc ấy.
    /// </summary>
    private static void WarmSpeaker(Microsoft.UI.Xaml.Window window)
    {
        if (window.Content is not { } content || content == _warmed) return;
        _warmed = content;
        void Warm()
        {
            if (Environment.TickCount64 - _warmedAt < 2000) return;
            _warmedAt = Environment.TickCount64;
            IPlatformApplication.Current?.Services.GetService<Services.Rewards.ISoundEffectService>()?.Preload();
        }

        content.AddHandler(Microsoft.UI.Xaml.UIElement.PointerMovedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => Warm()), true);
        content.AddHandler(Microsoft.UI.Xaml.UIElement.PointerPressedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => Warm()), true);
        content.AddHandler(Microsoft.UI.Xaml.UIElement.KeyDownEvent, new Microsoft.UI.Xaml.Input.KeyEventHandler((_, _) => Warm()), true);
        Warm();
    }

    /// <summary>Windows nền tối mà app nền sáng thì tên app thành chữ trắng trên nền nhạt, không đọc được.</summary>
    private static void PaintTitle(Microsoft.UI.Xaml.Window window)
    {
        if (_handle == 0 || window.Content is not { } content || Find(content, "AppTitle") is not { } title) return;
        bool dark = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        title.Foreground = new Microsoft.UI.Xaml.Media.SolidColorBrush(dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black);
    }

    private static Microsoft.UI.Xaml.Controls.TextBlock? Find(Microsoft.UI.Xaml.DependencyObject from, string name)
    {
        for (int i = 0; i < Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(from); i++)
        {
            var child = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(from, i);
            if (child is Microsoft.UI.Xaml.Controls.TextBlock text && text.Name == name) return text;
            if (Find(child, name) is { } found) return found;
        }

        return null;
    }

    /// <summary>
    /// Gọi trước khi chờ gửi nốt dữ liệu: người dùng mở lại được liền chứ không gọi trúng bản đang thoát.
    /// </summary>
    public static void Leave()
    {
        _handle = 0;
        try
        {
            AppInstance.GetCurrent().UnregisterKey();
        }
        catch (COMException ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    private static void Show()
    {
        if (_handle == 0) return;
        if (IsIconic(_handle)) ShowWindow(_handle, Restore);
        SetForegroundWindow(_handle);
    }

    private const int Restore = 9;

    [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int process);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(nint window);
    [DllImport("user32.dll")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32.dll")] private static extern bool IsIconic(nint window);
}
