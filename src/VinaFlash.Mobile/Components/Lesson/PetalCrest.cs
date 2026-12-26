namespace VinaFlash.Mobile.Components;

/// <summary>
/// Viền cánh sen nở lên từ mép bảng phản hồi khi trả lời đúng: các cánh vươn quá đà, vài hạt sen bắn lên rồi rơi, sau đó thu về mép phẳng.
/// </summary>
public sealed class PetalCrest : IDrawable
{
    /// <summary>Chỗ trống phía trên bảng để vẽ.</summary>
    public const double Room = 80;

    // Vị trí theo bề ngang, chiều cao và nửa bề rộng (dp), nở muộn hơn bao nhiêu; giữa cao, hai bên thấp dần
    private static readonly (float X, float Height, float Half, float Late)[] Back =
        [(0.08f, 26, 30, 0.14f), (0.25f, 36, 32, 0.08f), (0.42f, 46, 34, 0.02f), (0.58f, 46, 34, 0.02f), (0.75f, 36, 32, 0.08f), (0.92f, 26, 30, 0.14f)];

    private static readonly (float X, float Height, float Half, float Late)[] Front =
        [(0f, 16, 30, 0.18f), (0.165f, 25, 32, 0.12f), (0.335f, 33, 34, 0.06f), (0.665f, 33, 34, 0.06f), (0.835f, 25, 32, 0.12f), (1f, 16, 30, 0.18f), (0.5f, 42, 36, 0f)];

    private static readonly (float X, float Drift, float Rise, float Size)[] Seeds =
        [(0.24f, -22, 46, 4), (0.4f, -9, 58, 5.5f), (0.55f, 8, 52, 4.5f), (0.7f, 18, 60, 5), (0.82f, 26, 42, 3.5f)];

    public double Progress { get; set; } = 1;
    public Color Fill { get; set; } = Colors.Transparent;
    public Color Edge { get; set; } = Colors.Transparent;

    public void Draw(ICanvas canvas, RectF area)
    {
        if (Progress is <= 0 or >= 1) return;
        float t = (float)Progress;
        // Lớp sau đậm hơn, đứng xen giữa các cánh trước
        foreach (var petal in Back) Petal(canvas, area, petal, t, Edge, 0.55f);
        foreach (var petal in Front) Petal(canvas, area, petal, t, Fill, 1);

        canvas.FillColor = Edge;
        foreach (var (x, drift, rise, size) in Seeds)
        {
            float u = (t - 0.12f) / 0.7f;
            if (u is <= 0 or >= 1) continue;
            float px = area.Left + area.Width * x + drift * u, py = area.Bottom - rise * 4 * u * (1 - u);
            canvas.SaveState();
            canvas.Translate(px, py);
            canvas.Rotate(drift * 14 * u);
            canvas.FillEllipse(-size * 0.6f, -size, size * 1.2f, size * 2);
            canvas.RestoreState();
        }
    }

    /// <summary>Cánh sen: chân thon, bụng phình, đầu nhọn; gân giữa và viền mảnh để các cánh tách nhau.</summary>
    private void Petal(ICanvas canvas, RectF area, (float X, float Height, float Half, float Late) petal, float t, Color color, float alpha)
    {
        float open = (float)Motion.Keys(t, (petal.Late, 0), (petal.Late + 0.26, 1.16), (petal.Late + 0.38, 0.95), (0.68, 1), (1, 0));
        if (open <= 0) return;
        float x = area.Left + area.Width * petal.X, h = petal.Height * open, w = petal.Half * (0.75f + 0.25f * Math.Min(1, open)), floor = area.Bottom + 1;
        var path = new PathF(x - w * 0.62f, floor);
        path.CurveTo(x - w * 1.12f, floor - h * 0.42f, x - w * 0.62f, floor - h * 0.8f, x, floor - h);
        path.CurveTo(x + w * 0.62f, floor - h * 0.8f, x + w * 1.12f, floor - h * 0.42f, x + w * 0.62f, floor);
        canvas.Alpha = alpha;
        canvas.FillColor = color;
        canvas.FillPath(path);
        if (alpha < 1)
        {
            canvas.Alpha = 1;
            return;
        }

        canvas.Alpha = 0.7f;
        canvas.StrokeColor = Edge;
        canvas.StrokeSize = 1.5f;
        canvas.DrawPath(path);
        canvas.Alpha = 0.35f;
        canvas.DrawLine(x, floor - h * 0.2f, x, floor - h * 0.72f);
        canvas.Alpha = 1;
    }
}
