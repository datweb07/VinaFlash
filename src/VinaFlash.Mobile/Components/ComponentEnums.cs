namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ngữ nghĩa màu dùng chung cho các component (Chip, StatTile, ProgressBar, BottomSheet, OutlinedButton, PrimaryButton).
/// </summary>
public enum ComponentTone
{
    Neutral,
    Accent,
    Success,
    Warning,
    Error
}

/// <summary>
/// Trạng thái trực quan của ô đáp án trong Lesson Player.
/// </summary>
public enum AnswerOptionState
{
    Default,
    Selected,
    Correct,
    Wrong,

    /// <summary>Cặp đã nối đúng: vẫn hiện nhưng làm xám và không bấm được.</summary>
    Matched
}

/// <summary>
/// Helper đọc màu từ ResourceDictionary theo Light/Dark theme hiện tại (VinaFlash Design System).
/// </summary>
internal static class ThemeTokenHelper
{
    public static bool IsDark =>
        Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;

    public static (Color Background, Color Foreground, Color Border) GetTonePalette(ComponentTone tone)
    {
        return tone switch
        {
            // Phụ / Đã chọn (Sky Blue #1CB0F6)
            ComponentTone.Accent => (
                Themed("SecondarySoft"),
                Themed("SecondaryText"),
                Themed("Secondary")
            ),
            // Chính / Đúng / Hoàn tất (Green #58CC02 / #58A700)
            ComponentTone.Success => (
                Themed("SuccessSoft"),
                Themed("TextPrimary"),
                Themed("SuccessShadow")
            ),
            // Chuỗi / Điểm (Streak Orange #FF9600)
            ComponentTone.Warning => (
                Themed("WarningSoft"),
                Themed("WarningText"),
                Themed("Warning")
            ),
            // Lỗi / Sai / Tim (Red #FF4B4B)
            ComponentTone.Error => (
                Themed("ErrorSoft"),
                Themed("Error"),
                Themed("Error")
            ),
            // Mặc định (Elevated Surface #F7F7F7 / #202F36)
            _ => (
                Themed("SurfaceElevated"),
                Themed("TextPrimary"),
                Themed("Border")
            )
        };
    }

    public static Color Get(string key)
    {
        // Chưa có App (lúc dựng thử component) thì chưa có token nào để đọc
        if (Microsoft.Maui.Controls.Application.Current is not { } app) return Colors.Transparent;
        if (app.Resources.TryGetValue(key, out var value) && value is Color color) return color;
#if DEBUG
        // Thiếu màu trong design/tokens.json: báo ngay lúc phát triển thay vì lặng lẽ dùng màu khác
        throw new KeyNotFoundException(key);
#else
        return Colors.Transparent;
#endif
    }

    /// <summary>Màu theo cặp token "{name}Light" / "{name}Dark".</summary>
    public static Color Themed(string name) => Get(name + (IsDark ? "Dark" : "Light"));

    /// <summary>Hai token khác họ cho nền sáng và nền tối.</summary>
    public static Color Pick(string lightKey, string darkKey) => Get(IsDark ? darkKey : lightKey);

    public static (Color Face, Color Shadow, Color Text) GetFilledButtonPalette(ComponentTone tone)
    {
        var family = tone switch
        {
            ComponentTone.Accent => "ButtonSecondary",
            ComponentTone.Error => "ButtonDanger",
            ComponentTone.Warning => "ButtonGold",
            _ => "ButtonPrimary"
        };
        return (Get(family + "Face"), Get(family + "Shadow"), Get("OnColor"));
    }
}
