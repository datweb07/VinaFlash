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

    public static Color GetColor(string lightKey, string darkKey, Color fallback)
    {
        var key = IsDark ? darkKey : lightKey;
        if (Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out var value) == true
            && value is Color color)
        {
            return color;
        }

        return fallback;
    }

    public static (Color Background, Color Foreground, Color Border) GetTonePalette(ComponentTone tone)
    {
        return tone switch
        {
            // Phụ / Đã chọn (Sky Blue #1CB0F6)
            ComponentTone.Accent => (
                GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF")),
                GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D")),
                GetColor("SecondaryLight", "SecondaryDark", Color.FromArgb("#1CB0F6"))
            ),
            // Chính / Đúng / Hoàn tất (Green #58CC02 / #58A700)
            ComponentTone.Success => (
                GetColor("SuccessSoftLight", "SuccessSoftDark", Color.FromArgb("#D7FFB8")),
                GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B")),
                GetColor("SuccessShadowLight", "SuccessShadowDark", Color.FromArgb("#58A700"))
            ),
            // Chuỗi / Điểm (Streak Orange #FF9600)
            ComponentTone.Warning => (
                GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FFF3DB")),
                GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#C47000")),
                GetColor("WarningLight", "WarningDark", Color.FromArgb("#FF9600"))
            ),
            // Lỗi / Sai / Tim (Red #FF4B4B)
            ComponentTone.Error => (
                GetColor("ErrorSoftLight", "ErrorSoftDark", Color.FromArgb("#FFDFE0")),
                GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B")),
                GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#FF4B4B"))
            ),
            // Mặc định (Elevated Surface #F7F7F7 / #202F36)
            _ => (
                GetColor("SurfaceElevatedLight", "SurfaceElevatedDark", Color.FromArgb("#F7F7F7")),
                GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B")),
                GetColor("BorderLight", "BorderDark", Color.FromArgb("#E5E5E5"))
            )
        };
    }

    public static Color Get(string key) =>
        Microsoft.Maui.Controls.Application.Current?.Resources.TryGetValue(key, out var value) == true && value is Color color
            ? color
            : Colors.Transparent;

    /// <summary>Màu theo cặp token "{name}Light" / "{name}Dark".</summary>
    public static Color Themed(string name) => Get(name + (IsDark ? "Dark" : "Light"));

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
