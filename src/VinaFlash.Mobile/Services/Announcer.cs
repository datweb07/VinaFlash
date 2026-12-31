namespace VinaFlash.Mobile;

/// <summary>Câu báo cho người dùng trình đọc màn hình.</summary>
internal static class Announcer
{
    public static void Say(string text)
    {
#if WINDOWS
        // MAUI ném lỗi khi cửa sổ đang ở trên không phải cửa sổ chính, và lỗi đó cắt ngang việc đang làm.
        // Tự tìm một món đọc được trong cửa sổ ấy rồi báo qua nó
        var windows = Microsoft.Maui.Controls.Application.Current?.Windows ?? [];
        var front = windows.FirstOrDefault(w => w.IsActivated) ?? (windows.Count > 0 ? windows[0] : null);
        if ((front?.Handler?.PlatformView as Microsoft.UI.Xaml.Window)?.Content is { } root && PeerIn(root) is { } peer)
        {
            peer.RaiseNotificationEvent(Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
                Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent, text, "VinaFlash");
        }
#else
        SemanticScreenReader.Default.Announce(text);
#endif
    }

#if WINDOWS
    private static Microsoft.UI.Xaml.Automation.Peers.AutomationPeer? PeerIn(Microsoft.UI.Xaml.DependencyObject at)
    {
        if (at is Microsoft.UI.Xaml.Controls.TextBlock or Microsoft.UI.Xaml.Controls.Control
            && Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement((Microsoft.UI.Xaml.UIElement)at) is { } peer) return peer;
        for (int i = 0, all = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChildrenCount(at); i < all; i++)
        {
            if (PeerIn(Microsoft.UI.Xaml.Media.VisualTreeHelper.GetChild(at, i)) is { } found) return found;
        }

        return null;
    }
#endif
}
