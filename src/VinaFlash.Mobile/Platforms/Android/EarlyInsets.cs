using AndroidX.Core.View;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>
/// MAUI xin lề hệ thống ở lượt vẽ thứ hai. Lượt đó phải chờ trang nạp xong, nên trên máy yếu trang nằm dưới
/// thanh trạng thái gần một giây rồi mới tụt xuống. Ở đây đặt sẵn đúng lề ấy khi trang vừa gắn vào cửa sổ,
/// trước lượt đo đầu tiên; MAUI tính lại sau đó ra cùng con số nên không có gì nhảy.
/// </summary>
internal static class EarlyInsets
{
    public static void Attach(View body)
    {
        if (body is not Layout { SafeAreaEdges: var edges } || edges == SafeAreaEdges.None) return;
        body.HandlerChanged += (_, _) =>
        {
            if (body.Handler?.PlatformView is not global::Android.Views.View view) return;
            view.ViewAttachedToWindow += (_, _) => Apply(view);
        };
    }

    private static void Apply(global::Android.Views.View view)
    {
        // Đã có lề thì là gắn lại, MAUI giữ nguyên lề cũ
        if (view.PaddingTop > 0 || ViewCompat.GetRootWindowInsets(view) is not { } insets) return;
        if (insets.GetInsets(WindowInsetsCompat.Type.SystemBars() | WindowInsetsCompat.Type.DisplayCutout()) is not { } bars) return;
        view.SetPadding(bars.Left, bars.Top, bars.Right, bars.Bottom);
    }
}
