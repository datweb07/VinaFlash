using VinaFlash.Application.Exercises;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Services;

/// <summary>Trang dùng được phím tắt.</summary>
public interface IKeyTarget
{
    /// <returns>true nếu phím đã được dùng.</returns>
    bool OnKey(LessonKey key, bool typing);
}

/// <summary>Nơi mọi nền tảng đưa phím về. Đang có hộp thoại hay bảng đáy thì chỉ Esc có tác dụng: đóng lớp đó. Trên Windows, Esc ở trang thường là quay lại.</summary>
public static class Keyboarding
{
    public static bool Press(LessonKey key, bool typing)
    {
        if (AppShell.Main is not { } shell) return false;
        LabSeen.Note("Key", $"{key}");
        if (shell.Navigation.ModalStack.LastOrDefault() is { } top)
        {
            if (top is IKeyTarget layer && layer.OnKey(key, typing)) return true;
            return key == LessonKey.Escape ? top.SendBackButtonPressed() : key == LessonKey.Enter && !typing && Go(Seen(top));
        }

        if (shell.CurrentPage is IKeyTarget page ? page.OnKey(key, typing) : shell.CurrentPage is { } other && Answer(other, key, typing)) return true;
        return key == LessonKey.Escape && OperatingSystem.IsWindows() && Leave(shell);
    }

    /// <summary>Esc trên trang thường: đang gõ thì rời ô nhập trước, bấm lần nữa mới quay lại, để không mất chữ vì lỡ tay.</summary>
    private static bool Leave(Shell shell)
    {
        if (shell.CurrentPage is not { } page) return false;
        if (Typing(page) is { } box)
        {
#if WINDOWS
            Platforms.Windows.WindowsKeys.LetGo(box);
#else
            box.Unfocus();
#endif
            return true;
        }

        return shell.SendBackButtonPressed();
    }

    /// <summary>
    /// Windows báo "chữ đã đổi" trễ một nhịp, nên gõ liền hoặc để trình giữ mật khẩu gõ hộ rồi Enter ngay thì trang còn thấy ô trống.
    /// Chờ một nhịp rồi mới nộp.
    /// </summary>
    public static Task SettleAsync() => OperatingSystem.IsWindows() ? Task.Delay(80) : Task.CompletedTask;

    /// <summary>Ô đang có con trỏ. Null nếu không gõ ở đâu.</summary>
    public static InputView? Typing(IVisualTreeElement parent)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (child is InputView { IsFocused: true } box) return box;
            if (Typing(child) is { } inside) return inside;
        }

        return null;
    }

    /// <summary>Đang có hộp thoại, bảng đáy hoặc màn ăn mừng phủ lên trang.</summary>
    public static bool HasLayer => AppShell.Main?.Navigation.ModalStack.Count > 0;

    /// <summary>
    /// Câu gõ chữ vừa hiện trên máy tính: con trỏ nằm sẵn trong ô để gõ được ngay, khỏi phải với chuột.
    /// Điện thoại thì không, vì bàn phím bật lên sẽ che mất câu hỏi.
    /// </summary>
    public static async Task StartTypingAsync(Page page)
    {
        if (!OperatingSystem.IsWindows()) return;
        // Trang vừa mở thì ô chưa kịp lên hình, gọi sớm quá là không ăn
        for (int i = 0; i < 10; i++)
        {
            await Task.Delay(100);
            if (HasLayer || AppShell.Main?.CurrentPage != page) return;
            if (Box(page) is { } box && (box.IsFocused || box.Focus())) return;
        }
    }

    private static Entry? Box(IVisualTreeElement parent)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (child is VisualElement { IsVisible: false }) continue;
            if (child is Entry { IsEnabled: true, IsReadOnly: false } box) return box;
            if (Box(child) is { } inside) return inside;
        }

        return null;
    }

    /// <summary>
    /// Mọi trang có câu trắc nghiệm mà không tự lo phím: đáp án in số thì bấm được số đó, Enter là nút đang mời đi tiếp.
    /// </summary>
    private static bool Answer(Page page, LessonKey key, bool typing)
    {
        if (typing || key is LessonKey.Escape or LessonKey.Space) return false;
        var seen = Seen(page);
        var feedback = seen.OfType<FeedbackPanel>().FirstOrDefault();
        var options = seen.OfType<AnswerOption>().ToList();
        if (key == LessonKey.Enter)
        {
            if (feedback is not null) return Run(feedback.Command, null);
            return (options.Count > 0 || page is Views.RoundPage) && Go(seen);
        }

        int choice = key - LessonKey.One;
        return feedback is null && choice < options.Count && options[choice].IsEnabled && Run(options[choice].Command, options[choice].CommandParameter);
    }

    // Nút xanh của hộp thoại nguy hiểm là "Hủy", nên Enter ở đó không bao giờ xóa gì
    private static bool Go(List<View> seen) => seen.OfType<PrimaryButton>().LastOrDefault(b => b.IsEnabled) is { } go && Run(go.Command, go.CommandParameter);

    private static List<View> Seen(Page page)
    {
        var seen = new List<View>();
        Collect(page, seen);
        return seen;
    }

    private static bool Run(System.Windows.Input.ICommand? command, object? parameter)
    {
        if (command?.CanExecute(parameter) != true) return false;
        command.Execute(parameter);
        return true;
    }

    private static void Collect(IVisualTreeElement parent, List<View> seen)
    {
        foreach (var child in parent.GetVisualChildren())
        {
            if (child is VisualElement { IsVisible: false }) continue;
            if (child is FeedbackPanel or AnswerOption or PrimaryButton) seen.Add((View)child);
            else Collect(child, seen);
        }
    }
}
