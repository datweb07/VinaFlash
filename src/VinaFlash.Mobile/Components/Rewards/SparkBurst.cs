namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>
/// Tia lửa vàng bắn ra khi nắp rương bật. Mảng cố định, không cấp phát bộ nhớ lúc vẽ.
/// Máy yếu gọi <see cref="Halve"/> để vẽ nửa số hạt.
/// </summary>
public sealed class SparkBurst : IParticles
{
    private const int Count = 64;

    private struct Spark
    {
        public float Angle, Speed, Size, Spin, Life;
        public int Color;
    }

    // Bảng màu riêng của hiệu ứng: sáng hơn màu giao diện để nổi trên nền tối
    private static readonly Color[] Palette = [Color.FromArgb("#FFE58A"), Color.FromArgb("#FFC800"), Color.FromArgb("#FF9600"), Color.FromArgb("#FFFFFF"), Color.FromArgb("#78D6FF")];

    private readonly Spark[] _sparks = new Spark[Count];
    private int _count = Count;

    public SparkBurst()
    {
        var random = new Random(7); // mỗi lần mở trông như nhau để duyệt được
        for (int i = 0; i < Count; i++)
        {
            _sparks[i] = new Spark
            {
                // Quạt hướng lên trên, rộng khoảng 150 độ
                Angle = (float)(-Math.PI / 2 + (random.NextDouble() - 0.5) * 2.6),
                Speed = 150 + (float)random.NextDouble() * 230,
                Size = 3 + (float)random.NextDouble() * 5,
                Spin = (float)random.NextDouble() * 540 - 270,
                Life = 0.55f + (float)random.NextDouble() * 0.45f,
                Color = random.Next(Palette.Length)
            };
        }
    }

    /// <summary>0 tới 1. Từ 1 trở đi không vẽ gì.</summary>
    public double Progress { get; set; } = 1;

    public void Halve() => _count = Count / 2;

    public void Draw(ICanvas canvas, RectF area)
    {
        if (Progress is <= 0 or >= 1) return;
        float t = (float)Progress;
        for (int i = 0; i < _count; i++)
        {
            ref readonly var s = ref _sparks[i];
            float life = t / s.Life;
            if (life >= 1) continue;
            float travel = 1 - (1 - life) * (1 - life);
            float x = area.Center.X + MathF.Cos(s.Angle) * s.Speed * travel;
            float y = area.Center.Y + MathF.Sin(s.Angle) * s.Speed * travel + 190 * life * life;
            float size = s.Size * (1 - life * 0.6f);
            canvas.Alpha = life < 0.7f ? 1 : (1 - life) / 0.3f;
            canvas.FillColor = Palette[s.Color];
            if (i % 3 == 0)
            {
                canvas.SaveState();
                canvas.Translate(x, y);
                canvas.Rotate(s.Spin * life);
                canvas.FillRectangle(-size, -size / 2, size * 2, size);
                canvas.RestoreState();
            }
            else
            {
                canvas.FillCircle(x, y, size * 0.7f);
            }
        }

        canvas.Alpha = 1;
    }
}

/// <summary>Chùm tia sáng sau lưng rương. Chỉ vẽ một lần; xoay bằng thuộc tính Rotation nên không tốn công vẽ lại.</summary>
public sealed class LightRays : IDrawable
{
    private const int Rays = 12;
    private static readonly Color Inner = Color.FromArgb("#66FFE58A");
    private static readonly Color Outer = Color.FromArgb("#00FFE58A");

    public void Draw(ICanvas canvas, RectF area)
    {
        float radius = Math.Min(area.Width, area.Height) / 2;
        var path = new PathF();
        for (int i = 0; i < Rays; i++)
        {
            double a = i * 2 * Math.PI / Rays, half = Math.PI / Rays * (i % 2 == 0 ? 0.55 : 0.32);
            path.MoveTo(area.Center);
            path.LineTo(area.Center.X + (float)Math.Cos(a - half) * radius, area.Center.Y + (float)Math.Sin(a - half) * radius);
            path.LineTo(area.Center.X + (float)Math.Cos(a + half) * radius, area.Center.Y + (float)Math.Sin(a + half) * radius);
            path.Close();
        }

        canvas.SetFillPaint(new RadialGradientPaint([new PaintGradientStop(0, Inner), new PaintGradientStop(1, Outer)], new Point(0.5, 0.5), 0.5), area);
        canvas.FillPath(path);
    }
}
