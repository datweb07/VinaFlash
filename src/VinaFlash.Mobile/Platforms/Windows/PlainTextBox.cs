using Microsoft.Maui.Handlers;
using Microsoft.UI.Xaml.Controls;

namespace VinaFlash.Mobile.Platforms.Windows;

/// <summary>Ô nhập đã nằm trong khung của app thì bỏ khung và gạch chân riêng của Windows, nếu không sẽ thấy hai khung lồng nhau.</summary>
internal static class PlainTextBox
{
    public static void Attach()
    {
        EntryHandler.Mapper.AppendToMapping("vf_plain", (handler, view) => Plain(handler.PlatformView, view));
        EditorHandler.Mapper.AppendToMapping("vf_plain", (handler, view) => Plain(handler.PlatformView, view));
        // Windows soát lỗi theo một ngôn ngữ, còn người học gõ xen tiếng Việt và tiếng Anh: tên riêng cũng bị gạch đỏ
        // MAUI đặt lại mục này ở cả phần bàn phím nên phải tắt ở từng chỗ
        foreach (string key in new[] { nameof(ITextInput.IsSpellCheckEnabled), nameof(ITextInput.Keyboard), "vf_spelling" })
        {
            EntryHandler.Mapper.AppendToMapping(key, (handler, _) => handler.PlatformView.IsSpellCheckEnabled = false);
            EditorHandler.Mapper.AppendToMapping(key, (handler, _) => handler.PlatformView.IsSpellCheckEnabled = false);
        }
    }

    private static void Plain(TextBox box, IView view)
    {
        if (view is not View { Parent: Microsoft.Maui.Controls.Border }) return;
        var none = new Microsoft.UI.Xaml.Thickness(0);
        var clear = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent);
        box.BorderThickness = none;
        box.Resources["TextControlBorderThemeThickness"] = none;
        box.Resources["TextControlBorderThemeThicknessFocused"] = none;
        foreach (string state in new[] { "", "PointerOver", "Focused", "Disabled" }) box.Resources["TextControlBackground" + state] = clear;
    }
}
