using Microsoft.Maui.Controls.PlatformConfiguration;
using Microsoft.Maui.Controls.PlatformConfiguration.iOSSpecific;
using Page = Microsoft.Maui.Controls.Page;

namespace VinaFlash.Mobile.Components;

internal static class OverlayLook
{
    /// <summary>iPhone và Mac gỡ trang bên dưới khi mở lớp phủ thường; kiểu này giữ lại để nền mờ nhìn xuyên được.</summary>
    public static void CoverScreen(this Page page) => page.On<iOS>().SetModalPresentationStyle(UIModalPresentationStyle.OverFullScreen);
}

/// <summary>
/// Khung chung của hộp thoại và bảng đáy: nền mờ, mở và đóng có chuyển động, phím quay lại, chạm ra ngoài,
/// báo trình đọc màn hình. Lớp con chỉ dựng phần thẻ và nói thẻ chuyển động thế nào.
/// </summary>
public abstract class VfOverlayPage : ContentPage
{
    private readonly TaskCompletionSource<bool> _result = new();
    private readonly BoxView _scrim = new() { Opacity = 0 };
    private bool _closing;
    private bool _opened;

    protected VfOverlayPage()
    {
        this.CoverScreen();
        BackgroundColor = Colors.Transparent;
        Shell.SetNavBarIsVisible(this, false);
        Shell.SetTabBarIsVisible(this, false);
        _scrim.Color = ThemeTokenHelper.Get("DialogScrimColor");
        AutomationProperties.SetIsInAccessibleTree(_scrim, false);
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => Dismiss();
        _scrim.GestureRecognizers.Add(tap);
        // Nền mờ phủ sát mép màn hình, còn thẻ thì tránh thanh trạng thái và thanh điều hướng
        Root = new Grid();
        Content = new Grid { SafeAreaEdges = SafeAreaEdges.None, Children = { _scrim, Root } };
        Root.CascadeInputTransparent = false;
        Root.InputTransparent = true;
    }

    /// <summary>Hai lớp phủ cùng khóa không được mở chồng lên nhau.</summary>
    public abstract string Key { get; }

    public bool IsLocked { get; init; }

    /// <summary>true nếu người dùng đồng ý, false nếu đóng hoặc hủy.</summary>
    public Task<bool> Result => _result.Task;

    /// <summary>Đã nằm trên màn hình. Trước lúc đó chưa thấy trong chồng lớp phủ là chuyện bình thường.</summary>
    public bool IsShown { get; set; }

    /// <summary>Shell đã gỡ lớp này khi chuyển trang: trả lời thay như người dùng bấm hủy, để nơi đang chờ đi tiếp.</summary>
    public void Abandon()
    {
        _closing = true;
        _result.TrySetResult(false);
    }

    /// <summary>Chỗ đặt thẻ. Vùng trống không nhận chạm để chạm ra ngoài tới được nền mờ.</summary>
    protected Grid Root { get; }
    protected abstract Label Heading { get; }
    protected abstract Task ShowCardAsync();
    protected abstract Task HideCardAsync();

    /// <summary>Kéo bảng xuống thì nền sáng dần theo ngón tay.</summary>
    protected void DimBy(double amount) => _scrim.Opacity = Math.Clamp(amount, 0, 1);

    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_opened) return;
        _opened = true;
        _ = OpenAsync();
    }

    private async Task OpenAsync()
    {
        // Modal của Android gắn view trễ hơn OnAppearing một nhịp
        await Motion.ShownAsync(_scrim);
        _ = Motion.Fade(_scrim, 1, MotionTokens.Standard);
        await ShowCardAsync();
        if (Heading.Handler is not null) Heading.SetSemanticFocus();
    }

    protected override bool OnBackButtonPressed()
    {
        Dismiss();
        return true;
    }

    /// <summary>Người dùng tự gạt đi. Nút trong thẻ vẫn đóng được khi đang khóa.</summary>
    private void Dismiss()
    {
        if (!IsLocked) _ = CloseAsync(false);
    }

    public async Task CloseAsync(bool result)
    {
        if (_closing) return;
        _closing = true;
        try
        {
            _ = Motion.Fade(_scrim, 0, MotionTokens.Exit);
            await HideCardAsync();
            if (AppShell.Main?.Navigation.ModalStack.Contains(this) == true)
            {
                await AppShell.Main.Navigation.PopModalAsync(animated: false);
            }
        }
        finally
        {
            _result.TrySetResult(result);
        }
    }
}
