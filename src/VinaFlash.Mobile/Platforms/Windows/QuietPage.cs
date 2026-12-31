using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Có hộp thoại hay bảng đáy đang mở thì trang bên dưới im với trình đọc màn hình. Mắt thấy nền mờ là hiểu,
/// còn người nghe thì lạc xuống trang dưới mà không biết mình đang ở đâu.
/// </summary>
internal sealed partial class QuietPageHandler : PageHandler
{
    protected override ContentPanel CreatePlatformView() => new QuietPanel { CrossPlatformLayout = VirtualView };
}

internal sealed partial class QuietPanel : ContentPanel
{
    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    private bool IsCovered => AppShell.Main?.Navigation.ModalStack.LastOrDefault() is { Handler.PlatformView: { } top } && top != this;

    private sealed partial class Peer(QuietPanel owner) : FrameworkElementAutomationPeer(owner)
    {
        protected override IList<AutomationPeer> GetChildrenCore() => owner.IsCovered ? [] : base.GetChildrenCore();
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Pane;
        protected override bool IsContentElementCore() => false; // chỉ là khung, không để máy đọc dừng ở đây
        protected override bool IsControlElementCore() => false;
    }
}

/// <summary>Phím Tab đi hết hộp thoại thì quay vòng trong đó, không lọt xuống trang bên dưới.</summary>
internal static class LayerFocus
{
    public static void Keep(UIElement root) => root.GettingFocus += OnGettingFocus;

    private static void OnGettingFocus(UIElement sender, GettingFocusEventArgs e)
    {
        if (e.InputDevice != FocusInputDeviceKind.Keyboard || e.NewFocusedElement is not { } next) return;
        if (AppShell.Main?.Navigation.ModalStack.LastOrDefault()?.Handler?.PlatformView is not FrameworkElement layer || IsIn(next, layer) || !IsIn(next, sender)) return;
        var stay = e.Direction == FocusNavigationDirection.Previous ? FocusManager.FindLastFocusableElement(layer) : FocusManager.FindFirstFocusableElement(layer);
        if (stay is null || !e.TrySetNewFocusedElement(stay)) e.TryCancel();
    }

    /// <summary>Bàn phím còn đứng ở trang bên dưới lớp đang mở, vì lớp đó không có nút nào để nhận.</summary>
    public static bool IsLeftBehind(DependencyObject focused) =>
        AppShell.Main?.Navigation.ModalStack.LastOrDefault()?.Handler?.PlatformView is FrameworkElement layer && !IsIn(focused, layer);

    private static bool IsIn(DependencyObject? element, DependencyObject parent)
    {
        for (; element is not null; element = VisualTreeHelper.GetParent(element))
            if (element == parent) return true;
        return false;
    }
}
