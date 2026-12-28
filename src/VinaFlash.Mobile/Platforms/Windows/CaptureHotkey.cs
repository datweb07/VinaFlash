using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Capture;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Learner;
using VinaFlash.Mobile.Views;
using Windows.Graphics;
using Windows.System;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Phím tắt Ctrl+Alt+V: đọc bộ nhớ tạm đúng một lần lúc bấm rồi mở cửa sổ nhỏ ở góc màn hình. Không theo dõi bộ nhớ tạm,
/// chỉ chạy khi app đang mở hoặc thu nhỏ.
/// </summary>
internal static class CaptureHotkey
{
    private const string KeyName = "vf_capture_key";
    private const int Id = 0x5646, HotkeyMessage = 0x0312;
    private const uint Alt = 1, Control = 2, NoRepeat = 0x4000, UnicodeText = 13;

    private static readonly SubclassProc Hook = OnMessage; // giữ tham chiếu, nếu không bộ dọn rác thu mất
    private static nint _owner;
    private static Microsoft.Maui.Controls.Window? _window;
    private static CaptureView? _view;

    /// <summary>Các chữ đi cùng Ctrl+Alt; chuỗi rỗng là tắt.</summary>
    public static readonly IReadOnlyList<string> Choices = ["V", "D", "W", "Q", ""];

    public static string Key => Preferences.Default.Get(KeyName, Choices[0]);

    /// <summary>false khi app khác đang giữ phím này.</summary>
    public static bool Works { get; private set; }

    public static void Attach(Microsoft.Maui.Controls.Window main)
    {
        if (main.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
        _owner = WinRT.Interop.WindowNative.GetWindowHandle(native);
        SetWindowSubclass(_owner, Hook, Id, 0);
        var gate = IPlatformApplication.Current!.Services.GetRequiredService<LearnerGate>();
        gate.Changed += (_, _) => MainThread.BeginInvokeOnMainThread(Register);
        Register();
        main.Destroying += (_, _) =>
        {
            UnregisterHotKey(_owner, Id);
            _owner = 0;
            if (_window is { } open) Microsoft.Maui.Controls.Application.Current?.CloseWindow(open);
        };
    }

    public static void Change(string key)
    {
        Preferences.Default.Set(KeyName, key);
        Register();
    }

    private static void Register()
    {
        if (_owner == 0) return;
        UnregisterHotKey(_owner, Id);
        bool wanted = Key.Length > 0 && IPlatformApplication.Current!.Services.GetRequiredService<LearnerGate>().IsOn(LearnerFeatures.Capture);
        Works = wanted && RegisterHotKey(_owner, Id, Control | Alt | NoRepeat, Key[0]);
    }

    private static nint OnMessage(nint window, uint message, nint w, nint l, nuint id, nuint data)
    {
        if (message == HotkeyMessage && w == Id) Safely.Run(OpenAsync);
        return DefSubclassProc(window, message, w, l);
    }

    private static async Task OpenAsync()
    {
        string? text = ReadClipboard();
        await IPlatformApplication.Current!.Services.GetRequiredService<CaptureService>().OpenedAsync();
        if (_window is null) Create();
        else (_window.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Activate();
        await _view!.LookAsync(text);
    }

    private static void Create()
    {
        _view = new CaptureView();
        var page = new ContentPage
        {
            Title = AppStrings.BatChu, BackgroundColor = ThemeTokenHelper.Themed("Canvas"),
            Content = new ScrollView { Padding = new Thickness(DesignTokens.Space16), Content = _view }
        };
        // Tên cửa sổ không dùng dấu: MAUI gửi nó qua bảng mã cũ của máy, "Bắt chữ" thành "B?t ch?" trên thanh tác vụ và Alt+Tab
        var window = _window = new Microsoft.Maui.Controls.Window(page) { Title = "VinaFlash" };
        window.Created += (_, _) => Place(window);
        window.Destroying += (_, _) => (_window, _view) = (null, null);
        Microsoft.Maui.Controls.Application.Current!.OpenWindow(window);
    }

    /// <summary>Góc dưới bên phải của màn hình đang có con trỏ, luôn nằm trên, Esc để đóng.</summary>
    private static void Place(Microsoft.Maui.Controls.Window window)
    {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window native) return;
        var app = native.AppWindow;
        GetCursorPos(out var cursor);
        var area = DisplayArea.GetFromPoint(new PointInt32(cursor.X, cursor.Y), DisplayAreaFallback.Nearest).WorkArea;
        // Dời sang màn hình đó trước rồi mới lấy độ phóng của nó
        app.Move(new PointInt32(area.X, area.Y));
        double scale = GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(native)) / 96d;
        int width = Math.Min(area.Width, (int)(400 * scale)), height = Math.Min(area.Height, (int)(460 * scale)), gap = (int)(16 * scale);
        app.MoveAndResize(new RectInt32(area.X + area.Width - width - gap, area.Y + area.Height - height - gap, width, height));
        if (app.Presenter is OverlappedPresenter presenter)
        {
            presenter.IsAlwaysOnTop = true;
            presenter.IsMinimizable = presenter.IsMaximizable = false;
        }

        if (native.Content is { } root)
        {
            var escape = new Microsoft.UI.Xaml.Input.KeyboardAccelerator { Key = VirtualKey.Escape };
            escape.Invoked += (_, e) =>
            {
                e.Handled = true;
                Microsoft.Maui.Controls.Application.Current?.CloseWindow(window);
            };
            root.KeyboardAccelerators.Add(escape);
            // Không thì rê chuột vào đâu cũng hiện bong bóng "Esc"
            root.KeyboardAcceleratorPlacementMode = Microsoft.UI.Xaml.Input.KeyboardAcceleratorPlacementMode.Hidden;
        }

        native.Activate();
    }

    /// <summary>Đọc thẳng từ Windows vì lúc bấm phím, cửa sổ của app không ở trên cùng.</summary>
    private static string? ReadClipboard()
    {
        if (!OpenClipboard(_owner)) return null;
        try
        {
            nint handle = GetClipboardData(UnicodeText);
            if (handle == 0) return null;
            nint text = GlobalLock(handle);
            try
            {
                return text == 0 ? null : Marshal.PtrToStringUni(text);
            }
            finally
            {
                GlobalUnlock(handle);
            }
        }
        finally
        {
            CloseClipboard();
        }
    }

    private delegate nint SubclassProc(nint window, uint message, nint w, nint l, nuint id, nuint data);

    [StructLayout(LayoutKind.Sequential)]
    private struct Point { public int X, Y; }

    [DllImport("comctl32.dll")] private static extern bool SetWindowSubclass(nint window, SubclassProc proc, nuint id, nuint data);
    [DllImport("comctl32.dll")] private static extern nint DefSubclassProc(nint window, uint message, nint w, nint l);
    [DllImport("user32.dll")] private static extern bool RegisterHotKey(nint window, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] private static extern bool UnregisterHotKey(nint window, int id);
    [DllImport("user32.dll")] private static extern bool GetCursorPos(out Point point);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(nint window);
    [DllImport("user32.dll")] private static extern bool OpenClipboard(nint owner);
    [DllImport("user32.dll")] private static extern bool CloseClipboard();
    [DllImport("user32.dll")] private static extern nint GetClipboardData(uint format);
    [DllImport("kernel32.dll")] private static extern nint GlobalLock(nint handle);
    [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(nint handle);
}
