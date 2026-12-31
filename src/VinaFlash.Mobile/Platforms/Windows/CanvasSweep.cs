using System.Runtime.CompilerServices;
using Microsoft.Graphics.Canvas.UI.Xaml;
using Microsoft.Maui.Graphics.Win2D;
using Microsoft.Maui.Handlers;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Dọn khung vẽ Win2D mà MAUI bỏ sót. Mỗi lần hiện lại, MAUI tạo một <see cref="CanvasControl"/> mới; rời màn thì khung cũ vẫn nằm
/// trong khối chứa, khung giữ hàm vẽ của khối, khối giữ khung, nên cả hai không bao giờ được thu hồi. Ảnh đại diện, thanh tiến độ,
/// đường kẻ đều vẽ kiểu này: đổi thẻ vài trăm lần là mất vài trăm MB. Ở đây đợi hết nhịp hiện tại, còn ở ngoài màn thì cắt hẳn.
/// </summary>
internal static class CanvasSweep
{
    public static void Attach()
    {
        GraphicsViewHandler.Mapper.AppendToMapping("vf_canvas", (handler, _) => Watch(handler.PlatformView.Content as W2DGraphicsView));
        ShapeViewHandler.Mapper.AppendToMapping("vf_canvas", (handler, _) => Watch(handler.PlatformView));
    }

    private static void Watch(W2DGraphicsView? view)
    {
        if (view is null) return;
        view.Unloaded -= Left;
        view.Unloaded += Left;
    }

    // Hàm tĩnh, không giữ gì của trang: giữ ở đây thì thành rò kiểu khác
    private static void Left(object sender, RoutedEventArgs e)
    {
        var view = (W2DGraphicsView)sender;
        view.DispatcherQueue?.TryEnqueue(DispatcherQueuePriority.Low, () =>
        {
            if (view.IsLoaded || view.Content is not CanvasControl canvas) return;
            canvas.RemoveFromVisualTree();
            view.Content = null;
            try
            {
                Kept(view) = null;
            }
            catch (MissingFieldException)
            {
                // Bản MAUI sau đổi tên trường: chỉ mất phần dọn này, khung vẫn vẽ như thường
            }
        });
    }

    [UnsafeAccessor(UnsafeAccessorKind.Field, Name = "_canvasControl")]
    private static extern ref CanvasControl? Kept(W2DGraphicsView view);
}
