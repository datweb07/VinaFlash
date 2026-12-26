using VinaFlash.Application.Energy;

namespace VinaFlash.Mobile.Components;

/// <summary>Bình năng lượng trên màn hình: mực nắng dâng, hạ theo số thật và gợn sóng khi đổi.</summary>
public sealed class EnergyJar : GraphicsView
{
    private readonly JarArt _art = new();
    private bool _shown;

    public EnergyJar(double size)
    {
        Drawable = _art;
        InputTransparent = true;
        (WidthRequest, HeightRequest) = (size, size);
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    /// <summary>Lần đầu hiện thẳng số thật, những lần sau mới diễn.</summary>
    public void Show(EnergyDto energy)
    {
        _art.IsUnlimited = energy.IsUnlimited;
        _art.IsLow = !energy.IsUnlimited && energy.Balance < energy.LessonCost;
        float to = Math.Clamp((float)energy.Balance / Math.Max(1, energy.Max), 0, 1), from = _art.Level;
        bool moves = _shown && Math.Abs(to - from) > 0.01f;
        _shown = true;
        if (!moves || Motion.Reduced)
        {
            _art.Level = to;
            Invalidate();
            return;
        }

        if (to > from) _ = Motion.Pulse(this, 1.12, MotionTokens.Emphasis);
        _ = Motion.RunAsync(this, "pour", MotionTokens.Progress, t =>
        {
            _art.Level = from + (to - from) * (float)t;
            _art.Wave = (float)t * 2;
            Invalidate();
        }, Easing.CubicOut);
    }

    /// <summary>Gợn sóng nhẹ khi bình đứng ở chỗ trung tâm của bảng.</summary>
    public void Ripple() => Motion.Loop(this, "wave", 2600, t =>
    {
        _art.Wave = (float)t;
        Invalidate();
    }, laps: Motion.Laps(2600));
}
