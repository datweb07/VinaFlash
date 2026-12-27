using Microsoft.Maui.Handlers;
using Microsoft.Maui.Platform;
using UIKit;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>
/// Ô nhập mở sẵn bàn phím tiếng Anh khi câu trả lời là tiếng Anh. Bàn phím Telex đổi "is" thành "í" nên câu đúng cũng bị tính sai.
/// Máy không cài bàn phím tiếng Anh thì giữ bàn phím đang dùng.
/// </summary>
internal sealed class EnglishField : MauiTextField
{
    public bool IsEnglish { get; private set; }

    public override UITextInputMode TextInputMode =>
        IsEnglish ? UITextInputMode.ActiveInputModes.FirstOrDefault(m => m.PrimaryLanguage?.StartsWith("en", StringComparison.Ordinal) == true) ?? base.TextInputMode : base.TextInputMode;

    public void TypeEnglish(bool english)
    {
        if (IsEnglish == english) return;
        IsEnglish = english;
        if (IsFirstResponder) ReloadInputViews();
    }
}

internal sealed class EnglishEntryHandler : EntryHandler
{
    protected override MauiTextField CreatePlatformView() => new EnglishField { BorderStyle = UITextBorderStyle.None, ClipsToBounds = true };
}

internal static class AppleTyping
{
    /// <summary>Tắt mọi thứ tự sửa chữ: viết hoa đầu câu, sửa lỗi, ngoặc cong, gạch dài đều làm câu đúng thành sai.</summary>
    public static void Apply(object? native, bool english)
    {
        if (native is EnglishField field) field.TypeEnglish(english);
        if (native is not IUITextInputTraits) return;
        var capitals = english ? UITextAutocapitalizationType.None : UITextAutocapitalizationType.Sentences;
        switch (native)
        {
            case UITextField box:
                box.AutocapitalizationType = capitals;
                if (!english) break;
                box.AutocorrectionType = UITextAutocorrectionType.No;
                box.SpellCheckingType = UITextSpellCheckingType.No;
                box.SmartQuotesType = UITextSmartQuotesType.No;
                box.SmartDashesType = UITextSmartDashesType.No;
                box.SmartInsertDeleteType = UITextSmartInsertDeleteType.No;
                break;
            case UITextView box:
                box.AutocapitalizationType = capitals;
                if (!english) break;
                box.AutocorrectionType = UITextAutocorrectionType.No;
                box.SpellCheckingType = UITextSpellCheckingType.No;
                box.SmartQuotesType = UITextSmartQuotesType.No;
                box.SmartDashesType = UITextSmartDashesType.No;
                box.SmartInsertDeleteType = UITextSmartInsertDeleteType.No;
                break;
        }
    }
}
