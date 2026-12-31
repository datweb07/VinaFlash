using Foundation;
using ObjCRuntime;
using UIKit;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile;

public partial class AppDelegate
{
    /// <summary>
    /// Thanh menu của macOS. Giới thiệu, Thoát (Cmd Q), Hoàn tác, Sao chép... là menu chuẩn của hệ thống và tự có tiếng Việt;
    /// ở đây thêm Cài đặt (Cmd phẩy) và bỏ các mục app không dùng.
    /// </summary>
    public override void BuildMenu(IUIMenuBuilder builder)
    {
        base.BuildMenu(builder);
        if (builder.System != UIMenuSystem.MainSystem) return;
        builder.RemoveMenu(UIMenuIdentifier.Format.GetConstant()!);
        builder.RemoveMenu(UIMenuIdentifier.File.GetConstant()!);
        builder.RemoveMenu(UIMenuIdentifier.Services.GetConstant()!);
        var settings = UIKeyCommand.Create(new NSString(","), UIKeyModifierFlags.Command, new Selector("vfOpenSettings:"));
        settings.Title = $"{AppStrings.Settings}…";
        builder.InsertSiblingMenuAfter(UIMenu.Create(string.Empty, null, UIMenuIdentifier.None, UIMenuOptions.DisplayInline, [settings]), UIMenuIdentifier.About.GetConstant()!);
    }

    [Export("vfOpenSettings:")]
    public void OpenSettings(NSObject sender)
    {
        // Đang học dở hoặc đang có hộp thoại thì không chen ngang
        if (AppShell.Main is not { CurrentPage: not (Views.SettingsPage or Views.LessonPlayerPage), Navigation.ModalStack.Count: 0 }) return;
        App.OpenRoute("settings");
    }
}
