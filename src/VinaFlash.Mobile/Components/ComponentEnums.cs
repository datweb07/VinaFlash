namespace VinaFlash.Mobile.Components;

/// <summary>
/// Ngữ nghĩa màu dùng chung cho các component (Chip, StatTile, ProgressBar, BottomSheet, OutlinedButton).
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
    Wrong
}

/// <summary>
/// Helper đọc màu từ ResourceDictionary theo Light/Dark theme hiện tại.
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
            ComponentTone.Accent => (
                GetColor("PrimarySoftLight", "PrimarySoftDark", Color.FromArgb("#E8F0FE")),
                GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#1A73E8")),
                GetColor("PrimaryLight", "PrimaryDark", Color.FromArgb("#1A73E8"))
            ),
            ComponentTone.Success => (
                GetColor("SuccessSoftLight", "SuccessSoftDark", Color.FromArgb("#E6F4EA")),
                GetColor("SuccessLight", "SuccessDark", Color.FromArgb("#1E8E3E")),
                GetColor("SuccessLight", "SuccessDark", Color.FromArgb("#1E8E3E"))
            ),
            ComponentTone.Warning => (
                GetColor("WarningSoftLight", "WarningSoftDark", Color.FromArgb("#FEF7E0")),
                GetColor("WarningTextLight", "WarningTextDark", Color.FromArgb("#B06000")),
                GetColor("WarningLight", "WarningDark", Color.FromArgb("#F9AB00"))
            ),
            ComponentTone.Error => (
                GetColor("ErrorSoftLight", "ErrorSoftDark", Color.FromArgb("#FCE8E6")),
                GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#D93025")),
                GetColor("ErrorLight", "ErrorDark", Color.FromArgb("#D93025"))
            ),
            _ => (
                GetColor("SurfaceHoverLight", "SurfaceHoverDark", Color.FromArgb("#F1F3F4")),
                GetColor("TextSecondaryLight", "TextSecondaryDark", Color.FromArgb("#5F6368")),
                GetColor("BorderLight", "BorderDark", Color.FromArgb("#DADCE0"))
            )
        };
    }
}
