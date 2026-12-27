using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Cách phản hồi khi nhấn, dùng chung cho mọi thứ chạm được: lún xuống tức thì và rung nhẹ, thả thì nảy lên.
/// Kéo ngón ra ngoài rồi thả: nền tảng không gọi Clicked nên thao tác bị hủy, mặt nút vẫn nảy về chỗ cũ.
/// </summary>
public sealed class PressBehavior
{
    private readonly VisualElement _face;
    private readonly Func<double> _depth;
    private readonly VisualElement? _shadow;

    private PressBehavior(VisualElement face, Func<double> depth, VisualElement? shadow)
    {
        _face = face;
        _depth = depth;
        _shadow = shadow;
    }

    /// <summary>
    /// <paramref name="source"/> nhận chạm, <paramref name="face"/> lún xuống. Có <paramref name="shadow"/> thì ẩn khi lún,
    /// không có thì mặt mờ đi một chút để vẫn thấy là đang nhấn.
    /// </summary>
    public static PressBehavior Attach(Button source, VisualElement face, Func<double>? depth = null, VisualElement? shadow = null)
    {
        var behavior = new PressBehavior(face, depth ?? (() => DesignTokens.SizePressDepth), shadow);
        source.Pressed += (_, _) => behavior.Press();
        // Lớp nhận chạm trong suốt phủ lên mặt nút: vệt loang xám của Android phải khuất, mặt nút lún xuống đã là phản hồi.
        // Không để 0 hẳn vì Android sẽ coi như đang ẩn và trình đọc màn hình bỏ qua.
        // iPhone và Mac bỏ qua chạm ở view mờ dưới 0,01 (tính cả sai số làm tròn), nên chừa xa mốc đó
        if (source != face) source.Opacity = ThisDevice.IsApple ? 0.03 : 0.01;
        source.Released += (_, _) => behavior.Release();
        // Bị gỡ hoặc chuyển trang lúc còn đang nhấn: không để lại nút lún
        source.Unloaded += (_, _) => behavior.Reset();
        if (OperatingSystem.IsMacCatalyst()) behavior.Watch(source);
        return behavior;
    }

    /// <summary>Trên Mac, rê chuột tới đâu thì chỗ bấm được ở đó nhạt đi một chút.</summary>
    private void Watch(Button source)
    {
        var pointer = new PointerGestureRecognizer();
        pointer.PointerEntered += (_, _) => Hover(source.IsEnabled);
        pointer.PointerExited += (_, _) => Hover(false);
        source.GestureRecognizers.Add(pointer);
    }

    private void Hover(bool over)
    {
        _rest = over ? 0.88 : 1;
        if (!_pressed) Dim(_rest);
    }

    public void Press()
    {
        Motion.PressIn(_face, _depth());
        if (_shadow is not null) _shadow.Opacity = 0;
        else Dim(0.75);
        _pressed = true;
        IPlatformApplication.Current?.Services.GetService<IHapticFeedbackService>()?.Play(HapticEffect.Tap);
    }

    public void Release()
    {
        Restore();
        _ = Motion.PressOut(_face);
    }

    private void Reset()
    {
        Restore();
        Motion.Stop(_face, "press", settle: false);
        _face.TranslationY = 0;
    }

    private bool _pressed;

    private void Restore()
    {
        if (!_pressed) return;
        _pressed = false;
        if (_shadow is not null) _shadow.Opacity = 1;
        Dim(_rest);
    }

    private double _dim = 1, _rest = 1;

    /// <summary>Làm nhạt so với độ mờ sẵn có của mặt nút, để nút đang tắt vẫn mờ như cũ.</summary>
    private void Dim(double to)
    {
        if (to == _dim) return;
        _face.Opacity *= to / _dim;
        _dim = to;
    }
}
