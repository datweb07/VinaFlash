using VinaFlash.Application.Exercises;

namespace VinaFlash.Mobile.Services;

/// <summary>Trang dùng được phím tắt.</summary>
public interface IKeyTarget
{
    /// <returns>true nếu phím đã được dùng.</returns>
    bool OnKey(LessonKey key, bool typing);
}

/// <summary>Nơi mọi nền tảng đưa phím về. Đang có hộp thoại hay bảng đáy thì chỉ Esc có tác dụng: đóng lớp đó.</summary>
public static class Keyboarding
{
    public static bool Press(LessonKey key, bool typing)
    {
        if (Shell.Current is not { } shell) return false;
        if (shell.Navigation.ModalStack.LastOrDefault() is { } top) return key == LessonKey.Escape && top.SendBackButtonPressed();
        return shell.CurrentPage is IKeyTarget page && page.OnKey(key, typing);
    }
}
