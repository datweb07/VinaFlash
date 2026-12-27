using Foundation;
using ObjCRuntime;
using UIKit;
using UserNotifications;
using VinaFlash.Application.Common;
using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Platforms.Apple;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile;

public static class Program
{
    private static void Main(string[] args)
    {
        UIApplication.Main(args, null, typeof(AppDelegate));
    }
}

/// <summary>Lối vào chung của iOS và macOS. Thanh menu của macOS nằm ở phần còn lại của lớp, trong Platforms/MacCatalyst.</summary>
[Register("AppDelegate")]
public partial class AppDelegate : MauiUIApplicationDelegate
{
    protected override MauiApp CreateMauiApp() => MauiProgram.CreateMauiApp();

    public override bool FinishedLaunching(UIApplication application, NSDictionary? launchOptions)
    {
        // Phải có người nhận trước khi app mở xong, nếu không lần chạm vào thông báo đã mở app sẽ bị bỏ mất
        UNUserNotificationCenter.Current.Delegate = new AppleReminders.Listener();
        return base.FinishedLaunching(application, launchOptions!);
    }

    public override bool OpenUrl(UIApplication application, NSUrl url, NSDictionary options)
    {
        if (AppLink.RouteOf(url.AbsoluteString) is not { } route) return base.OpenUrl(application, url, options);
        if (Views.PaymentPage.Showing is { } showing && route == $"payment?order={showing:N}") return true;
        App.OpenRoute(route);
        return true;
    }

    /// <summary>Phím không ai nhận thì đi ngược lên tới đây. Đang gõ chữ thì ô nhập đã nhận trước, chỉ Esc tới được.</summary>
    public override void PressesBegan(NSSet<UIPress> presses, UIPressesEvent evt)
    {
        foreach (var press in presses.ToArray())
        {
            if (AppleKeys.Read(press.Key) is not { } key) continue;
            bool typing = AppleKeys.IsTyping;
            // Enter trong ô nhập đã được chính ô đó báo cho trang, tính thêm ở đây là bấm hai lần
            if (typing && key == LessonKey.Enter) continue;
            if (Keyboarding.Press(key, typing)) return;
        }

        base.PressesBegan(presses, evt);
    }
}
