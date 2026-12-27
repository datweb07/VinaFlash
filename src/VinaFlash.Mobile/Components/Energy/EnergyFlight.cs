namespace VinaFlash.Mobile.Components;

/// <summary>Vài hạt nắng bay từ bình tới nút vừa bấm, để thấy năng lượng đi đâu.</summary>
public static class EnergyFlight
{
    private const int Drops = 5;
    private const double Size = 20;

    public static async Task PlayAsync(Grid stage, VisualElement from, VisualElement to)
    {
        if (Motion.Reduced || from.Width <= 0 || to.Width <= 0) return;
        var start = Center(from, stage);
        var end = Center(to, stage);
        await Task.WhenAll(Enumerable.Range(0, Drops).Select(FlyAsync));

        async Task FlyAsync(int i)
        {
            await Motion.Delay(i * 45);
            var drop = new GraphicsView
            {
                Drawable = new SunDrop(), WidthRequest = Size, HeightRequest = Size, InputTransparent = true, ZIndex = 30,
                HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
                TranslationX = start.X - Size / 2, TranslationY = start.Y - Size / 2
            };
            AutomationProperties.SetIsInAccessibleTree(drop, false);
            Grid.SetRowSpan(drop, Math.Max(1, stage.RowDefinitions.Count));
            stage.Add(drop);
            try
            {
                await Motion.FlyTo(drop, end.X - Size / 2 + (i - Drops / 2) * 14, end.Y - Size / 2, bend: i % 2 == 0 ? 46 : -30, endScale: 0.6,
                    milliseconds: MotionTokens.Flight - (Drops - 1) * 45);
            }
            finally
            {
                stage.Remove(drop);
            }
        }
    }

    /// <summary>Ô trong danh sách cuộn không biết mình đang ở đâu trên màn hình, nên phải hỏi hệ thống.</summary>
    private static Point Center(VisualElement view, VisualElement root)
    {
#if ANDROID
        if (view.Handler?.PlatformView is Android.Views.View inner && root.Handler?.PlatformView is Android.Views.View outer)
        {
            int[] a = new int[2], b = new int[2];
            inner.GetLocationInWindow(a);
            outer.GetLocationInWindow(b);
            double density = inner.Resources?.DisplayMetrics?.Density ?? 1;
            return new Point((a[0] - b[0]) / density + view.Width / 2, (a[1] - b[1]) / density + view.Height / 2);
        }
#elif VF_APPLE
        if (Platforms.Apple.Screen.Place(view) is { } from && Platforms.Apple.Screen.Place(root) is { } under) return new Point(from.Center.X - under.X, from.Center.Y - under.Y);
#endif
        var at = WordFlight.Place(view, root);
        return new Point(at.X + view.Width / 2, at.Y + view.Height / 2);
    }
}
