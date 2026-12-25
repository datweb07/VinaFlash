using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Components.Avatar;

/// <summary>Gương mặt của tôi ở góc trái mọi tab, chạm để mở hồ sơ. Khách thì là hình người trung tính.</summary>
public sealed class ProfileButton : VfComponent
{
    private readonly MyAvatar _mine = IPlatformApplication.Current!.Services.GetRequiredService<MyAvatar>();

    public ProfileButton()
    {
        Loaded += (_, _) =>
        {
            _mine.Changed += Invalidate;
            Invalidate();
            _ = _mine.RefreshAsync();
        };
        Unloaded += (_, _) => _mine.Changed -= Invalidate;
    }

    protected override View Build()
    {
        View face = _mine.Current is { } avatar ? new AvatarView(avatar, 38) : Icon(VfIcons.Guest, 32);
        face.HorizontalOptions = face.VerticalOptions = LayoutOptions.Center;
        return Tappable(new Grid { WidthRequest = 48, HeightRequest = 48, Children = { face } }, AppStrings.Profile,
            () => _ = Shell.Current.GoToAsync("profile"));
    }

    protected override View BuildSkeleton() => Block(38, 38, 999);
}
