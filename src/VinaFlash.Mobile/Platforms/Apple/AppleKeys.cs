using UIKit;
using VinaFlash.Application.Exercises;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Đọc phím từ bàn phím của Mac hoặc bàn phím rời của iPad.</summary>
internal static class AppleKeys
{
    public static LessonKey? Read(UIKey? key)
    {
        // Phím kèm Cmd, Ctrl, Option là lệnh của hệ thống hoặc của thanh menu
        if (key is null || (key.ModifierFlags & (UIKeyModifierFlags.Command | UIKeyModifierFlags.Control | UIKeyModifierFlags.Alternate)) != 0) return null;
        return key.KeyCode switch
        {
            UIKeyboardHidUsage.Keyboard1 or UIKeyboardHidUsage.Keypad1 => LessonKey.One,
            UIKeyboardHidUsage.Keyboard2 or UIKeyboardHidUsage.Keypad2 => LessonKey.Two,
            UIKeyboardHidUsage.Keyboard3 or UIKeyboardHidUsage.Keypad3 => LessonKey.Three,
            UIKeyboardHidUsage.Keyboard4 or UIKeyboardHidUsage.Keypad4 => LessonKey.Four,
            UIKeyboardHidUsage.KeyboardReturnOrEnter or UIKeyboardHidUsage.KeypadEnter => LessonKey.Enter,
            UIKeyboardHidUsage.KeyboardSpacebar => LessonKey.Space,
            UIKeyboardHidUsage.KeyboardEscape => LessonKey.Escape,
            _ => null
        };
    }

    public static bool IsTyping => Screen.Window is { } window && Find(window) is UITextField or UITextView;

    private static UIView? Find(UIView view)
    {
        if (view.IsFirstResponder) return view;
        foreach (var child in view.Subviews)
        {
            if (Find(child) is { } found) return found;
        }

        return null;
    }
}
