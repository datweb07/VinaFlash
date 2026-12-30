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
    private static readonly LivingViews<List<Action>> Listeners = new();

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

    private static int _version;

    private static void Repaint()
    {
        _version++;
        // Chép ra trước: vẽ lại có thể dựng thêm component và ghi vào danh sách
        foreach (var repaints in Listeners.Shown()) repaints.ForEach(repaint => repaint());
    }

    /// <summary>Vẽ lại khi giao diện đổi. View đang ẩn thì được vẽ lại lúc hiện ra.</summary>
    /// <param name="painted">
    /// View đã tự tô lúc dựng: chỉ tô lại khi giao diện thật sự đổi. Tô thêm một lần lúc hiện ra làm mỗi trang mở chậm gần gấp đôi trên máy yếu.
    /// </param>
    public static void OnDesignThemeChanged(this VisualElement view, Action repaint, bool painted = false)
    {
        int seen = painted ? _version : -1;
        Listeners.Of(view).Add(Paint);
        view.Loaded += (_, _) =>
        {
            if (!painted || seen != _version) Paint();
        };

        void Paint()
        {
            seen = _version;
            repaint();
        }
    }
}
