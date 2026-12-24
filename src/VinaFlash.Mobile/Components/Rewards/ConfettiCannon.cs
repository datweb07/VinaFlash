namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Pháo giấy bắn chéo lên từ hai góc dưới rồi rơi lả tả. Mảng cố định, không cấp phát bộ nhớ lúc vẽ.</summary>
public sealed class ConfettiCannon : IParticles
{
    private const int Count = 72;

    private struct Piece
    {
        public float Angle, Reach, Size, Spin, Sway, Delay;
        public int Color;
    }

    private readonly Piece[] _pieces = new Piece[Count];
    private int _count = Count;

    public ConfettiCannon()
    {
        var random = new Random(11);
        for (int i = 0; i < Count; i++)
        {
            _pieces[i] = new Piece
            {
                Angle = (float)(Math.PI * (0.30 + random.NextDouble() * 0.17)), // 54 tới 85 độ so với mặt đất
                Reach = 0.55f + (float)random.NextDouble() * 0.6f,
                Size = 5 + (float)random.NextDouble() * 6,
                Spin = 3 + (float)random.NextDouble() * 9,
                Sway = (float)(random.NextDouble() * Math.PI * 2),
                Delay = (float)random.NextDouble() * 0.12f,
                Color = random.Next(CelebrationCanvasDrawable.ConfettiPalette.Length)
            };
        }
    }

    /// <summary>0 tới 1. Từ 1 trở đi không vẽ gì.</summary>
    public double Progress { get; set; } = 1;

    public void Halve() => _count = Count / 2;

    public void Draw(ICanvas canvas, RectF area)
    {
        if (Progress is <= 0 or >= 1) return;
        for (int i = 0; i < _count; i++)
        {
            ref readonly var p = ref _pieces[i];
            float t = ((float)Progress - p.Delay) / (1 - p.Delay);
            if (t <= 0) continue;
            bool left = i % 2 == 0;
            float burst = 1 - MathF.Pow(1 - Math.Min(1, t * 1.6f), 3);
            float x = MathF.Cos(p.Angle) * p.Reach * area.Width * burst + MathF.Sin(t * 6 + p.Sway) * 12 * t;
            float y = area.Height - MathF.Sin(p.Angle) * p.Reach * area.Height * 0.8f * burst + area.Height * 0.55f * t * t;
            canvas.Alpha = t < 0.7f ? 1 : (1 - t) / 0.3f;
            canvas.FillColor = CelebrationCanvasDrawable.ConfettiPalette[p.Color];
            canvas.SaveState();
            canvas.Translate(left ? area.Left + x : area.Right - x, y);
            canvas.Rotate(t * p.Spin * 60);
            canvas.FillRectangle(-p.Size / 2, -p.Size * 0.35f, p.Size, p.Size * 0.7f * MathF.Abs(MathF.Cos(t * p.Spin + p.Sway)) + 1);
            canvas.RestoreState();
        }

        canvas.Alpha = 1;
    }
}
