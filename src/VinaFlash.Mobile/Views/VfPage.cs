using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Views;

/// <summary>Khung chung của các trang dựng bằng component: tiêu đề, thân cuộn, thanh tab (nếu là trang tab).</summary>
public abstract class VfPage : ContentPage
{
    protected VfPage(string title, bool back = false, bool profile = false, AppTab? tab = null, View? trailing = null)
    {
        Title = title;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);

        Body = new VerticalStackLayout { Spacing = 12, Padding = new Thickness(20, 8, 20, tab is null ? 32 : 128) };

        // All: bàn phím bật lên thì trang co lại, nút ở đáy không bị che
        var root = new Grid { SafeAreaEdges = SafeAreaEdges.All, RowDefinitions = [new(GridLength.Auto), new(GridLength.Star)] };
        root.Add(_header = new TabHeader { Title = title, ShowBack = back, ShowProfile = profile, Trailing = trailing });
        root.Add(new ScrollView { Content = Body }, 0, 1);

        if (tab is { } active)
        {
            var bar = new AppTabBar { ActiveTab = active };
            root.Add(bar);
            Grid.SetRowSpan(bar, 2);
        }

        Content = root;
    }

    private readonly TabHeader _header;

    /// <summary>Đổi tên trang khi trang đổi việc, ví dụ từ đăng nhập sang tạo tài khoản.</summary>
    protected void Rename(string title) => Title = _header.Title = title;

    protected VerticalStackLayout Body { get; }

    protected static T Service<T>() where T : notnull =>
        IPlatformApplication.Current!.Services.GetRequiredService<T>();

    /// <summary>Báo một việc đã xong mà không bắt người học bấm đóng.</summary>
    protected static void Toast(string message, ToastTone tone = ToastTone.Success) => Service<IVfOverlayService>().Toast(message, tone);

    protected static Label Styled(string text, string style)
    {
        var label = new Label { Text = text };
        label.SetDynamicResource(StyleProperty, style);
        return label;
    }

    /// <summary>
    /// Đóng trang này sau một việc chạy nền. Màn mừng thưởng có thể vừa phủ lên trên:
    /// lúc đó ".." chỉ đóng màn mừng, còn trang này vẫn nằm lại.
    /// </summary>
    protected Task CloseAsync()
    {
        if (Navigation.ModalStack.Count == 0) return Shell.Current.GoToAsync("..");
        Navigation.RemovePage(this);
        return Task.CompletedTask;
    }

    protected static void Go(string route) => _ = Shell.Current.GoToAsync(route);

    protected static ListRow Row(string icon, string title, string route, int badge = 0) =>
        new() { IconSource = icon, Title = title, BadgeCount = badge, Command = new Command(() => Go(route)) };
}
