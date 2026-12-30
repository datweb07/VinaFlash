namespace VinaFlash.Mobile.Components;

/// <summary>Trang tự chia hai cột khi cửa sổ rộng.</summary>
public interface IWidePage;

/// <summary>Trang con trượt vào, đổi tab mờ chéo. Thay cho hiệu ứng có sẵn của hệ thống để mọi máy chuyển trang như nhau.</summary>
public static class PageTransitions
{
    /// <summary>Bề ngang dễ đọc nhất của một trang trên máy tính bảng và máy tính.</summary>
    public const double Readable = 760;

    /// <summary>Bề ngang nhiều nhất của trang hai cột.</summary>
    private const double Spread = 1160;

    public static void Attach(Shell shell)
    {
        shell.DescendantAdded += (_, e) =>
        {
#if ANDROID
            if (e.Element is ContentPage { Content: { } content }) Platforms.Android.EarlyInsets.Attach(content);
#endif
            // Màn hình rộng: trang gom vào giữa, chữ không chạy dài hết màn hình. Lớp phủ thì vẫn che kín
            if (ThisDevice.IsWide && e.Element is ContentPage { Content: { } wide } and not VfOverlayPage) wide.MaximumWidthRequest = e.Element is IWidePage ? Spread : Readable;
            // iPhone và Mac đã có cảnh trượt trang của hệ thống, đi liền với cử chỉ vuốt từ mép
            if (ThisDevice.IsApple) return;
            // Trang con nằm thẳng trong mục của Shell; trang tab nằm trong ShellContent
            if (e.Element is ContentPage { Content: { } body, Parent: ShellSection }) SlideWhenShown(body);
        };
        shell.Navigated += (_, e) =>
        {
            if (e.Source is ShellNavigationSource.ShellSectionChanged && shell.CurrentPage is ContentPage { Content: { } body }) FadeTab(body);
        };
    }

    private static void SlideWhenShown(View body)
    {
        // Chỉ giấu trước khi trang lên màn hình; lên rồi thì chắc chắn được hiện lại
        body.Opacity = 0;
        body.Loaded += Enter;

        void Enter(object? sender, EventArgs e)
        {
            body.Loaded -= Enter;
            if (Motion.Reduced) _ = Motion.Fade(body, 1, MotionTokens.ReducedFade);
            else _ = Motion.SlideIn(body, 64);
        }
    }

    private static void FadeTab(View body)
    {
        // Thanh tab đứng yên, chỉ phần nội dung mờ vào
        if (body is not Grid root) return;
        foreach (var part in root.Children.OfType<View>())
        {
            if (part is AppTabBar bar)
            {
                bar.Bounce();
                continue;
            }

            part.Opacity = 0;
            _ = Motion.Fade(part, 1);
        }
    }
}
