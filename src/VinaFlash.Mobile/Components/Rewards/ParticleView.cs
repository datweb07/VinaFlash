using System.Diagnostics;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Một chùm hạt vẽ theo tiến độ 0 tới 1.</summary>
public interface IParticles : IDrawable
{
    double Progress { get; set; }

    /// <summary>Máy yếu: chỉ vẽ nửa số hạt.</summary>
    void Halve();
}

/// <summary>Lớp hạt trang trí. Hai khung hình liên tiếp quá chậm thì tự bớt nửa số hạt.</summary>
public sealed class ParticleView : GraphicsView
{
    private const double SlowFrame = 34;

    private readonly IParticles _particles;

    public ParticleView(IParticles particles)
    {
        _particles = particles;
        Drawable = particles;
        InputTransparent = true;
        AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    /// <summary>Báo để màn hình bỏ bớt hiệu ứng khác.</summary>
    public event Action? Slowed;

    public Task PlayAsync(double milliseconds, CancellationToken skip = default)
    {
        if (Motion.Reduced) return Task.CompletedTask;
        long last = Stopwatch.GetTimestamp();
        int slow = 0;
        return Motion.RunAsync(this, "particles", milliseconds, t =>
        {
            slow = Motion.Speed >= 1 && Stopwatch.GetElapsedTime(last).TotalMilliseconds > SlowFrame ? slow + 1 : 0;
            last = Stopwatch.GetTimestamp();
            if (slow == 2)
            {
                _particles.Halve();
                Slowed?.Invoke();
            }

            _particles.Progress = t;
            Invalidate();
        }, Easing.Linear, skip);
    }
}
