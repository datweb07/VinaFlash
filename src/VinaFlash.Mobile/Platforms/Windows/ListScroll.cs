using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Đưa một dòng của danh sách vào giữa phần nhìn thấy. Thay cho CollectionView.ScrollTo: trên Windows, lần gọi không hoạt họa
/// để lại một bộ xử lý chờ sẵn, tới lần cuộn kế tiếp thì kéo ngược danh sách về, và lỗi bên trong nó làm app tắt.
/// </summary>
internal static class ListScroll
{
    /// <param name="keys">true khi bấm nút này là để đi tới dòng đó.</param>
    /// <param name="covered">Phần đáy danh sách bị thứ khác che, ví dụ thanh tab.</param>
    public static void Center(CollectionView view, int index, bool animate, double covered, bool keys = false)
    {
        if (view.Handler?.PlatformView is not ListViewBase list) return;
        if (list.IsLoaded) Go();
        else list.Loaded += Later;

        void Later(object sender, RoutedEventArgs e)
        {
            list.Loaded -= Later;
            list.DispatcherQueue.TryEnqueue(Go);
        }

        void Go()
        {
            if (index < 0 || index >= list.Items.Count || Viewer(list) is not { Content: UIElement content } viewer) return;
            object item = list.Items[index];
            if (list.ContainerFromItem(item) is null) list.ScrollIntoView(item, ScrollIntoViewAlignment.Leading);
            list.UpdateLayout();
            if (list.ContainerFromItem(item) is not FrameworkElement cell) return;
            double top = cell.TransformToVisual(content).TransformPoint(new global::Windows.Foundation.Point(0, 0)).Y;
            double room = Math.Max(0, viewer.ViewportHeight - covered);
            // Dòng cao hơn chỗ trống thì ưu tiên phần dưới, nơi có nút bấm
            double offset = cell.ActualHeight > room ? top + cell.ActualHeight - room : top - (room - cell.ActualHeight) / 2;
            viewer.ChangeView(null, Math.Clamp(offset, 0, viewer.ScrollableHeight), null, disableAnimation: !animate);
            // Đang đi bằng phím Tab thì bàn phím theo tới đúng dòng đó, không ở lại nút vừa bấm
            if (keys && FocusManager.GetFocusedElement(list.XamlRoot) is Control { FocusState: FocusState.Keyboard })
                (FocusManager.FindLastFocusableElement(cell) as Control)?.Focus(FocusState.Keyboard);
        }
    }

    private static ScrollViewer? Viewer(DependencyObject parent)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if ((child as ScrollViewer ?? Viewer(child)) is { } found) return found;
        }

        return null;
    }
}
