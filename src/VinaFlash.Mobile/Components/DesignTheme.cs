using System.Runtime.CompilerServices;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Đầu mối cho việc đổi giao diện lúc đang chạy: nền sáng/tối và chế độ "Tăng độ tương phản".
/// Component tự vẽ màu đăng ký qua <see cref="OnDesignThemeChanged"/> để được vẽ lại.
/// </summary>
public static class DesignTheme
{
    private static readonly string[] ContrastKeys =
    [
        "ButtonPrimaryFace", "ButtonPrimaryShadow", "ButtonSecondaryFace", "ButtonSecondaryShadow",
        "ButtonDangerFace", "ButtonDangerShadow", "ButtonGoldFace", "ButtonGoldShadow"
    ];

    private static Microsoft.Maui.Controls.Application? _app;

    // Khóa yếu: trang đã đóng thì tự rơi khỏi danh sách, kể cả khi nền tảng quên báo Unloaded
    private static readonly ConditionalWeakTable<VisualElement, List<Action>> Listeners = new();

    public static bool IsHighContrast { get; private set; }

    public static void Initialize(Microsoft.Maui.Controls.Application app, bool highContrast)
    {
        _app = app;
        app.RequestedThemeChanged += (_, _) => Repaint();
        SetHighContrast(highContrast);
    }

    public static void SetHighContrast(bool enabled)
    {
        IsHighContrast = enabled;
        if (_app is null) return;

        foreach (var key in ContrastKeys)
        {
            if (_app.Resources.TryGetValue(key + (enabled ? "HC" : "Normal"), out var value))
            {
                _app.Resources[key] = value;
            }
        }

        Repaint();
    }

    private static void Repaint()
    {
        // Chép ra trước: vẽ lại có thể dựng thêm component và ghi vào danh sách
        foreach (var (view, repaints) in Listeners.ToArray())
        {
            if (view.IsLoaded) repaints.ForEach(repaint => repaint());
        }
    }

    /// <summary>Vẽ lại khi giao diện đổi. View đang ẩn thì được vẽ lại lúc hiện ra.</summary>
    public static void OnDesignThemeChanged(this VisualElement view, Action repaint)
    {
        Listeners.GetOrCreateValue(view).Add(repaint);
        view.Loaded += (_, _) => repaint();
    }
}
