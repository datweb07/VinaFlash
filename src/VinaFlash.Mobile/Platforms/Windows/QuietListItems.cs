using Microsoft.Maui.Controls.Handlers.Items;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>
/// Danh sách trong app không chọn cả dòng, chỉ bấm nút bên trong. Mặc định Windows vẫn cho phím Tab dừng ở từng dòng và
/// trình đọc màn hình đọc tên lớp .NET của dòng đó, nên khung dòng được bỏ khỏi cả hai.
/// </summary>
internal static class QuietListItems
{
    public static void Attach() => CollectionViewHandler.Mapper.AppendToMapping("vf_quiet_items", (handler, _) =>
    {
        if (handler.PlatformView is not ListViewBase list) return;
        list.ContainerContentChanging -= OnItem;
        list.ContainerContentChanging += OnItem;
        // Mặc định Tab chỉ dừng một lần trong cả danh sách rồi nhảy ra: các nút còn lại không tới được bằng bàn phím
        list.TabNavigation = KeyboardNavigationMode.Local;
        list.Loaded -= OnLoaded;
        list.Loaded += OnLoaded;
    });

    /// <summary>MAUI luôn đặt sẵn một khung "danh sách trống" vô hình mà phím Tab vẫn dừng ở đó.</summary>
    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (WindowsKeys.Find((DependencyObject)sender, "EmptyViewContentControl") is { } empty) empty.IsTabStop = false;
    }

    private static void OnItem(ListViewBase list, ContainerContentChangingEventArgs e)
    {
        e.ItemContainer.IsTabStop = false;
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetAccessibilityView(e.ItemContainer, AccessibilityView.Raw);
    }
}
