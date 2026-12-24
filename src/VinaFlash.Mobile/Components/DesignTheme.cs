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

    public static event Action? Changed;

    public static bool IsHighContrast { get; private set; }

    public static void Initialize(Microsoft.Maui.Controls.Application app, bool highContrast)
    {
        _app = app;
        app.RequestedThemeChanged += (_, _) => Changed?.Invoke();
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

        Changed?.Invoke();
    }

    /// <summary>
    /// Vẽ lại khi giao diện đổi. Chỉ giữ đăng ký khi view đang hiển thị để trang đã đóng được thu hồi bộ nhớ.
    /// </summary>
    public static void OnDesignThemeChanged(this VisualElement view, Action repaint)
    {
        view.Loaded += (_, _) =>
        {
            Changed -= repaint;
            Changed += repaint;
            repaint();
        };
        view.Unloaded += (_, _) => Changed -= repaint;
    }
}
