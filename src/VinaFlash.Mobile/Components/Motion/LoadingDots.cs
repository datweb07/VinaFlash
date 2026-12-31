namespace VinaFlash.Mobile.Components;

/// <summary>Ba chấm nhịp nhàng, dùng khi nút đang chờ kết quả.</summary>
public sealed class LoadingDots : HorizontalStackLayout
{
    private readonly BoxView[] _dots;

    public LoadingDots()
    {
        Spacing = DesignTokens.Space4;
        InputTransparent = true;
        HorizontalOptions = LayoutOptions.Center;
        VerticalOptions = LayoutOptions.Center;
        _dots = [.. Enumerable.Range(0, 3).Select(_ => new BoxView
        {
            WidthRequest = 8,
            HeightRequest = 8,
            CornerRadius = DesignTokens.Space4,
            VerticalOptions = LayoutOptions.Center
        })];
        foreach (var dot in _dots) Add(dot);
        IsVisible = false;
    }

    public Color Color
    {
        set
        {
            foreach (var dot in _dots) dot.Color = value;
        }
    }

    public bool IsRunning
    {
        get => IsVisible;
        set
        {
            if (IsVisible == value) return;
            IsVisible = value;
            if (!value)
            {
                Motion.Stop(this, "dots");
                return;
            }

            // Từng chấm nhấc lên lệch pha nhau; giảm chuyển động thì ba chấm đứng yên
            Motion.Loop(this, "dots", 900, t =>
            {
                for (int i = 0; i < _dots.Length; i++)
                {
                    double wave = Math.Max(0, Math.Sin((t - i * 0.16) * 2 * Math.PI));
                    _dots[i].TranslationY = -5 * wave;
                    _dots[i].Opacity = 0.55 + 0.45 * wave;
                }
            }, laps: 0);
        }
    }
}
