namespace VinaFlash.Mobile.Components.Rewards;

public enum CelebrationCanvasMode
{
    Confetti = 0,
    Starburst = 1,
    FlameEmbers = 2,
    SparkleFly = 3
}

/// <summary>
/// Bộ vẽ hiệu ứng 60fps thuần Microsoft.Maui.Graphics (0 package đồ họa ngoài).
/// Thiết kế zero-allocation trong Draw() bằng mảng struct cố định để tránh GC pause trên máy tầm trung.
/// </summary>
public sealed class CelebrationCanvasDrawable : IDrawable
{
    private const int ParticleCount = 48;

    internal static readonly Color[] ConfettiPalette =
    [
        Color.FromArgb("#58CC02"), // Primary Green
        Color.FromArgb("#FFC800"), // Gold XP
        Color.FromArgb("#1CB0F6"), // Sky Blue
        Color.FromArgb("#FF9600"), // Streak Orange
        Color.FromArgb("#CE82FF"), // Achievement Purple
        Color.FromArgb("#FF4B4B")  // Coral Red
    ];

    private static readonly Color[] FlamePalette =
    [
        Color.FromArgb("#FF9600"),
        Color.FromArgb("#FFC800"),
        Color.FromArgb("#FF6B00"),
        Color.FromArgb("#FFE066")
    ];

    private readonly Particle[] _particles = new Particle[ParticleCount];
    private readonly Random _rng = new();

    private CelebrationCanvasMode _mode = CelebrationCanvasMode.Confetti;
    private double _progress;
    private bool _isActive;

    public double Progress
    {
        get => _progress;
        set => _progress = Math.Clamp(value, 0.0, 1.0);
    }

    public bool IsActive
    {
        get => _isActive;
        set => _isActive = value;
    }

    public void Configure(CelebrationCanvasMode mode)
    {
        _mode = mode;
        _progress = 0;
        _isActive = true;

        var palette = mode == CelebrationCanvasMode.FlameEmbers ? FlamePalette : ConfettiPalette;

        for (int i = 0; i < _particles.Length; i++)
        {
            double angle = (Math.PI * 2.0 * i / _particles.Length) + (_rng.NextDouble() * 0.4);
            _particles[i] = new Particle
            {
                XNorm = (float)_rng.NextDouble(),
                YNorm = (float)(-_rng.NextDouble() * 0.35),
                Angle = (float)angle,
                Speed = (float)(0.45 + _rng.NextDouble() * 0.95),
                Size = (float)(6.0 + _rng.NextDouble() * 8.0),
                SpinSpeed = (float)(4.0 + _rng.NextDouble() * 8.0),
                Phase = (float)(_rng.NextDouble() * Math.PI * 2.0),
                Color = palette[i % palette.Length],
                IsCircle = i % 3 == 0
            };
        }
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (!_isActive || dirtyRect.Width <= 0 || dirtyRect.Height <= 0)
        {
            return;
        }

        float w = dirtyRect.Width;
        float h = dirtyRect.Height;
        float t = (float)_progress;

        switch (_mode)
        {
            case CelebrationCanvasMode.Confetti:
                DrawConfetti(canvas, w, h, t);
                break;
            case CelebrationCanvasMode.Starburst:
                DrawStarburst(canvas, w, h, t);
                break;
            case CelebrationCanvasMode.FlameEmbers:
                DrawFlameEmbers(canvas, w, h, t);
                break;
            case CelebrationCanvasMode.SparkleFly:
                DrawSparkleFly(canvas, w, h, t);
                break;
        }
    }

    private void DrawConfetti(ICanvas canvas, float w, float h, float t)
    {
        float fadeOut = t > 0.72f ? Math.Clamp(1f - ((t - 0.72f) / 0.28f), 0f, 1f) : 1f;

        for (int i = 0; i < _particles.Length; i++)
        {
            ref readonly var p = ref _particles[i];
            float y = (p.YNorm + t * (0.95f + p.Speed * 0.65f)) * h;
            if (y < -20 || y > h + 20) continue;

            float drift = MathF.Sin((t * 6.5f) + p.Phase) * 26f;
            float x = (p.XNorm * w) + drift;
            float flip = MathF.Abs(MathF.Cos((t * p.SpinSpeed) + p.Phase));

            canvas.FillColor = p.Color.WithAlpha(fadeOut * 0.92f);
            if (p.IsCircle)
            {
                canvas.FillCircle(x, y, p.Size * 0.42f);
            }
            else
            {
                float rectW = p.Size;
                float rectH = Math.Max(2.5f, p.Size * 0.6f * flip);
                canvas.FillRoundedRectangle(x - rectW * 0.5f, y - rectH * 0.5f, rectW, rectH, 2f);
            }
        }
    }

    private void DrawStarburst(ICanvas canvas, float w, float h, float t)
    {
        float cx = w * 0.5f;
        float cy = h * 0.44f;
        float maxRadius = MathF.Min(w, h) * 0.46f;
        float alpha = t < 0.15f ? t / 0.15f : Math.Clamp(1f - ((t - 0.55f) / 0.45f), 0f, 1f);

        // Vòng hào quang tỏa sáng từ tâm
        float ringRadius = maxRadius * (0.28f + t * 0.72f);
        canvas.StrokeColor = Color.FromArgb("#FFC800").WithAlpha(alpha * 0.35f);
        canvas.StrokeSize = 3f;
        canvas.DrawCircle(cx, cy, ringRadius);

        // Các hạt sao bắn tỏa ra
        for (int i = 0; i < _particles.Length; i++)
        {
            ref readonly var p = ref _particles[i];
            float r = maxRadius * p.Speed * MathF.Pow(t, 0.7f);
            float angle = p.Angle + (t * 0.45f);
            float x = cx + MathF.Cos(angle) * r;
            float y = cy + MathF.Sin(angle) * r;
            float radius = p.Size * 0.45f * (1f - t * 0.4f);

            canvas.FillColor = p.Color.WithAlpha(alpha * 0.9f);
            canvas.FillCircle(x, y, Math.Max(1.5f, radius));
        }
    }

    private void DrawFlameEmbers(ICanvas canvas, float w, float h, float t)
    {
        float cx = w * 0.5f;
        float baseY = h * 0.52f;
        float alpha = t > 0.7f ? Math.Clamp(1f - ((t - 0.7f) / 0.3f), 0f, 1f) : 1f;

        for (int i = 0; i < 32; i++)
        {
            ref readonly var p = ref _particles[i];
            float rise = t * h * (0.25f + p.Speed * 0.35f);
            float spread = MathF.Sin((t * 7f) + p.Phase) * 42f + (p.XNorm - 0.5f) * 140f;
            float x = cx + spread;
            float y = baseY - rise;
            float radius = p.Size * 0.4f * (1f - t * 0.55f);

            canvas.FillColor = p.Color.WithAlpha(alpha * 0.88f);
            canvas.FillCircle(x, y, Math.Max(1.5f, radius));
        }
    }

    private void DrawSparkleFly(ICanvas canvas, float w, float h, float t)
    {
        float startX = w * 0.5f;
        float startY = h * 0.46f;
        float targetX = w * 0.86f;
        float targetY = h * 0.08f;

        float ease = 1f - MathF.Pow(1f - t, 3f);
        float alpha = t > 0.8f ? Math.Clamp(1f - ((t - 0.8f) / 0.2f), 0f, 1f) : 1f;

        for (int i = 0; i < 24; i++)
        {
            ref readonly var p = ref _particles[i];
            float localT = Math.Clamp((ease * 1.25f) - (i * 0.015f), 0f, 1f);
            if (localT <= 0f) continue;

            // Quỹ đạo cong Bezier bậc 2 về góc trên phải (vị trí ví/stats)
            float ctrlX = startX + (p.XNorm - 0.5f) * 180f;
            float ctrlY = startY - 120f - (p.Speed * 80f);
            float inv = 1f - localT;

            float x = (inv * inv * startX) + (2f * inv * localT * ctrlX) + (localT * localT * targetX);
            float y = (inv * inv * startY) + (2f * inv * localT * ctrlY) + (localT * localT * targetY);

            canvas.FillColor = p.Color.WithAlpha(alpha * 0.92f);
            canvas.FillCircle(x, y, Math.Max(2f, p.Size * 0.4f * (1f - localT * 0.35f)));
        }
    }

    private struct Particle
    {
        public float XNorm;
        public float YNorm;
        public float Angle;
        public float Speed;
        public float Size;
        public float SpinSpeed;
        public float Phase;
        public Color Color;
        public bool IsCircle;
    }
}
