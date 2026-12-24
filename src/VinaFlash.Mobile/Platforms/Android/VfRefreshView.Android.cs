using Android.Views;
using Android.Widget;
using AndroidX.SwipeRefreshLayout.Widget;

namespace VinaFlash.Mobile.Components;

public sealed partial class VfRefreshView
{
    private ImageView? _spinner;
    private ViewTreeObserver? _observer;

    partial void Attach()
    {
        Detach();
        if (_inner.Handler?.PlatformView is not SwipeRefreshLayout layout) return;
        for (int i = 0; i < layout.ChildCount; i++)
        {
            if (layout.GetChildAt(i) is ImageView circle) _spinner = circle;
        }

        if (_spinner is null) return;
        _spinner.Alpha = 0;
        _observer = layout.ViewTreeObserver;
        if (_observer?.IsAlive == true) _observer.PreDraw += OnPreDraw;
    }

    partial void Detach()
    {
        if (_observer?.IsAlive == true) _observer.PreDraw -= OnPreDraw;
        _observer = null;
        _spinner = null;
    }

    // Vòng xoay gốc đi tới đâu, Flashy theo tới đó
    private void OnPreDraw(object? sender, ViewTreeObserver.PreDrawEventArgs e)
    {
        e.Handled = true;
        if (_shown || _spinner is not { Visibility: ViewStates.Visible, Height: > 0 } circle)
        {
            if (!_shown && _bubble.Opacity > 0 && !Motion.IsRunning(_bubble, "fade")) Follow(0);
            return;
        }

        Follow(Math.Clamp((circle.Top + circle.Height) / (2.0 * circle.Height), 0, 1));
    }
}
