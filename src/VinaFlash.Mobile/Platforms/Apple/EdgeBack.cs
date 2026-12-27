using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>
/// Vuốt từ mép trái để quay lại. Trang có việc phải hỏi trước (đang học dở, đang gọi AI) thì cử chỉ của hệ thống bị thay
/// bằng cử chỉ này: nó chỉ bấm hộ phím quay lại, còn trang tự quyết định rời đi hay hỏi.
/// </summary>
internal static class EdgeBack
{
    public static void Guard(ContentPage page)
    {
        UIScreenEdgePanGestureRecognizer? edge = null;
        page.Appearing += (_, _) => page.Dispatcher.Dispatch(() =>
        {
            if (Controller(page) is not { } controller) return;
            Allow(controller, false);
            if (edge is not null || controller.View is not { } view) return;
            edge = new UIScreenEdgePanGestureRecognizer(pan =>
            {
                if (pan.State == UIGestureRecognizerState.Ended && pan.TranslationInView(pan.View).X > 60) page.SendBackButtonPressed();
            }) { Edges = UIRectEdge.Left };
            view.AddGestureRecognizer(edge);
        });
        page.Disappearing += (_, _) =>
        {
            if (Controller(page) is { } controller) Allow(controller, true);
        };
    }

    private static UIViewController? Controller(Page page) => (page.Handler as IPlatformViewHandler)?.ViewController;

    private static void Allow(UIViewController controller, bool allowed)
    {
        if (controller.NavigationController is not { } stack) return;
        if (stack.InteractivePopGestureRecognizer is { } edge) edge.Enabled = allowed;
        // Từ iOS 26 vuốt ở giữa trang cũng quay lại được
        if (OperatingSystem.IsIOSVersionAtLeast(26) && stack.InteractiveContentPopGestureRecognizer is { } anywhere) anywhere.Enabled = allowed;
    }
}
