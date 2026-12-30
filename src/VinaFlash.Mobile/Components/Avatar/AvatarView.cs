using VinaFlash.Application.Avatar;

namespace VinaFlash.Mobile.Components.Avatar;

/// <summary>Ảnh đại diện ở mọi cỡ. Cỡ lớn có thể "thở" nhẹ; bong bóng trong danh sách luôn đứng yên.</summary>
public sealed class AvatarView : GraphicsView
{
    public static readonly BindableProperty ConfigProperty = BindableProperty.Create(nameof(Config), typeof(AvatarConfigDto), typeof(AvatarView),
        propertyChanged: (b, _, value) =>
        {
            var view = (AvatarView)b;
            if (value is AvatarConfigDto config) view._art.Config = config;
            view.Invalidate();
        });

    private readonly AvatarCanvasDrawable _art = new();

    public AvatarView()
    {
        Drawable = _art;
        BackgroundColor = Colors.Transparent;
        InputTransparent = true;
    }

    public AvatarView(AvatarConfigDto config, double size, bool alive = false) : this()
    {
        Config = config;
        WidthRequest = HeightRequest = size;
        if (!alive) return;
#if ANDROID
        // Hình vẽ bằng nhiều đường cong: phóng to nhỏ mà không giữ sẵn ảnh thì mỗi khung hình phải tô lại từ đầu, tốn cả một lõi
        HandlerChanged += (_, _) => (Handler?.PlatformView as Android.Views.View)?.SetLayerType(Android.Views.LayerType.Hardware, null);
#endif
        Motion.Breathe(this, 1, 1.025, 1, 2600);
    }

    public AvatarConfigDto? Config { get => (AvatarConfigDto?)GetValue(ConfigProperty); set => SetValue(ConfigProperty, value); }
}
