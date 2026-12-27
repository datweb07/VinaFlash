using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Services;
using Windows.System;
using Windows.UI.Core;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>Đưa phím của cửa sổ Windows về <see cref="Keyboarding"/>.</summary>
internal static class WindowsKeys
{
    public static void Attach(Microsoft.Maui.Controls.Window window)
    {
        if (window.Handler?.PlatformView is Microsoft.UI.Xaml.Window { Content: { } root }) root.PreviewKeyDown += OnKey;
    }

    private static void OnKey(object sender, KeyRoutedEventArgs e)
    {
        // Giữ phím không được tính là bấm nhiều lần, nếu không Enter vừa kiểm tra vừa nhảy sang câu sau
        if (e.KeyStatus.WasKeyDown || Read(e.Key) is not { } key || sender is not UIElement root) return;
        if (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down)) return;
        var focused = FocusManager.GetFocusedElement(root.XamlRoot);
        bool typing = focused is TextBox or PasswordBox or RichEditBox;
        // Người dùng đi bằng phím Tab tới một nút: Enter và dấu cách phải bấm đúng nút đó
        if (!typing && key is LessonKey.Enter or LessonKey.Space && focused is Control { FocusState: FocusState.Keyboard }) return;
        if (Keyboarding.Press(key, typing)) e.Handled = true;
    }

    private static LessonKey? Read(VirtualKey key) => key switch
    {
        VirtualKey.Number1 or VirtualKey.NumberPad1 => LessonKey.One,
        VirtualKey.Number2 or VirtualKey.NumberPad2 => LessonKey.Two,
        VirtualKey.Number3 or VirtualKey.NumberPad3 => LessonKey.Three,
        VirtualKey.Number4 or VirtualKey.NumberPad4 => LessonKey.Four,
        VirtualKey.Enter => LessonKey.Enter,
        VirtualKey.Space => LessonKey.Space,
        VirtualKey.Escape => LessonKey.Escape,
        _ => null
    };
}
