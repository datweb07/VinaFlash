using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;
using Windows.System;
using Windows.UI.Core;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>Đưa phím của cửa sổ Windows về <see cref="Keyboarding"/>.</summary>
internal static class WindowsKeys
{
    public static void Attach(Microsoft.Maui.Controls.Window window)
    {
        if (window.Handler?.PlatformView is not Microsoft.UI.Xaml.Window { Content: FrameworkElement root }) return;
        root.PreviewKeyDown += OnKey;
        root.GotFocus += Reveal;
        LayerFocus.Keep(root);
        root.LayoutUpdated += Calm;
        if (window.Page is Shell shell) shell.Navigated += (_, _) => _walking = false;

        void Calm(object? sender, object e)
        {
            if (Find(root, "NavigationViewBackButton") is not { } back) return;
            root.LayoutUpdated -= Calm;
            // Nút này nằm trên thanh tiêu đề nên Windows luôn trao bàn phím cho nó trước tiên: bấm phím cách để lật thẻ lại thành quay về
            back.IsTabStop = false;
            ToolTipService.SetToolTip(back, null);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(back, AppStrings.Back);
        }
    }

    /// <summary>
    /// Phần lớn nút của app là lớp bấm gần như trong suốt phủ lên mặt vẽ riêng (<see cref="Components.PressBehavior"/>),
    /// nên khung báo đang ở nút nào khi đi bằng phím Tab cũng mờ theo. Đang ở nút nào thì lớp đó hiện rõ, rời đi thì mờ lại.
    /// </summary>
    private static void ShowFrame(FrameworkElement focused)
    {
        double rest = focused.Opacity;
        if (rest is <= 0 or > 0.05) return;
        focused.Opacity = 1;
        focused.LostFocus += Fade;

        void Fade(object sender, RoutedEventArgs e)
        {
            focused.LostFocus -= Fade;
            focused.Opacity = rest;
        }
    }

    /// <summary>Windows chỉ cuộn cho nút vừa lọt vào mép dưới, nơi thanh tab nổi che mất nó.</summary>
    private static void Reveal(object sender, RoutedEventArgs e)
    {
        if (!_walking || sender is not FrameworkElement root) return;
        if (e.OriginalSource is not FrameworkElement { FocusState: FocusState.Keyboard } focused) return;
        ShowFrame(focused);
        double top = focused.TransformToVisual(root).TransformPoint(default).Y;
        if (top < EdgeRoom || top + focused.ActualHeight > root.ActualHeight - EdgeRoom)
            focused.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.5 });
    }

    private const double EdgeRoom = 120;

    // true khi người dùng đã tự đi bằng phím tới một nút của trang đang hiện
    private static bool _walking;

    internal static Control? Find(DependencyObject parent, string name)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is Control control && control.Name == name) return control;
            if (Find(child, name) is { } found) return found;
        }

        return null;
    }

    private static void OnKey(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is VirtualKey.Tab or VirtualKey.Left or VirtualKey.Right or VirtualKey.Up or VirtualKey.Down) _walking = true;
        // Giữ phím không được tính là bấm nhiều lần, nếu không Enter vừa kiểm tra vừa nhảy sang câu sau
        if (e.KeyStatus.WasKeyDown || Read(e.Key) is not { } key || sender is not UIElement root) return;
        if (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down)) return;
        var focused = FocusManager.GetFocusedElement(root.XamlRoot);
        bool typing = focused is TextBox or PasswordBox or RichEditBox;
        if (typing && key == LessonKey.Enter) Flush(focused as TextBox);
        bool press = !typing && key is LessonKey.Enter or LessonKey.Space && focused is Control;
        // Bảng chỉ có chữ thì bàn phím vẫn ở nút vừa mở nó: Enter ở đó mở chồng thêm bảng nữa
        if (press && focused is Control under && LayerFocus.IsLeftBehind(under))
        {
            Keyboarding.Press(key, typing);
            e.Handled = true;
            return;
        }

        // Người dùng đi bằng phím Tab tới một nút: Enter và dấu cách phải bấm đúng nút đó
        if (press && _walking && focused is Control { FocusState: FocusState.Keyboard }) return;
        // Trang vừa mở, hoặc nút vừa bấm bằng chuột đã biến mất, thì Windows tự trao bàn phím cho một nút khác, thường là "Quay lại":
        // người dùng không chọn nút đó nên không được bấm hộ
        if (Keyboarding.Press(key, typing) || press && !Keyboarding.HasLayer) e.Handled = true;
    }

    /// <summary>
    /// Windows báo "chữ đã đổi" trễ một nhịp. Gõ nhanh rồi Enter ngay thì trang còn giữ câu trả lời thiếu mấy chữ cuối và chấm sai,
    /// nên chép thẳng chữ đang thấy trong ô trước khi nộp.
    /// </summary>
    private static void Flush(TextBox? box)
    {
        var page = AppShell.Main?.Navigation.ModalStack.LastOrDefault() ?? AppShell.Main?.CurrentPage;
        if (box is null || page is null || Keyboarding.Typing(page) is not { IsReadOnly: false } input || input.Handler?.PlatformView != box) return;
        if (input is Entry { IsPassword: true } || input.Text == box.Text || string.IsNullOrEmpty(input.Text) && box.Text.Length == 0) return;
        input.Text = box.Text;
    }

    /// <summary>
    /// Rời ô nhập mà không nhảy sang ô kế tiếp: cách của MAUI là tắt ô một thoáng, Windows liền trao bàn phím cho ô sau,
    /// nên trang có ba ô thì phải bấm Esc bốn lần mới quay lại được.
    /// </summary>
    internal static void LetGo(InputView input)
    {
        DependencyObject? up = input.Handler?.PlatformView as DependencyObject;
        while (up is not null and not ScrollViewer { Name: not "ContentElement" }) up = VisualTreeHelper.GetParent(up);
        if (up is not ScrollViewer { IsTabStop: false } rest)
        {
            input.Unfocus();
            return;
        }

        rest.UseSystemFocusVisuals = false;
        rest.IsTabStop = true;
        rest.LostFocus += Done;
        if (rest.Focus(FocusState.Programmatic)) return;
        rest.LostFocus -= Done;
        rest.IsTabStop = false;
        input.Unfocus();

        void Done(object sender, RoutedEventArgs e)
        {
            rest.LostFocus -= Done;
            rest.IsTabStop = false;
        }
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
