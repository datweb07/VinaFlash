namespace VinaFlash.Mobile.Components;

/// <summary>
/// Bình năng lượng: chum đất nung bụng tròn đựng nắng. Vẽ trong khung 100 x 100, không cần file ảnh.
/// Còn ít thì nắng ngả màu hoàng hôn, không dùng màu đỏ báo động.
/// </summary>
internal sealed class JarArt : IDrawable
{
    private static readonly Color Clay = Color.FromArgb("#C8794A"), ClayDark = Color.FromArgb("#9C5730"), ClayLight = Color.FromArgb("#E7A877"),
        Hollow = Color.FromArgb("#5A3524"), Sun = Color.FromArgb("#FFC83D"), SunTop = Color.FromArgb("#FFE58A"),
        Dusk = Color.FromArgb("#F08A4B"), DuskTop = Color.FromArgb("#FFB37A"), White = Color.FromArgb("#FFFFFF");

    /// <summary>0 là cạn, 1 là đầy.</summary>
    public float Level { get; set; }

    /// <summary>Pha của mặt sóng, 0 đến 1.</summary>
    public float Wave { get; set; }
    public bool IsLow { get; set; }
    public bool IsUnlimited { get; set; }

    public void Draw(ICanvas canvas, RectF area)
    {
        float k = Math.Min(area.Width, area.Height) / 100;
        if (k <= 0) return;
        float x = area.Center.X - 50 * k, y = area.Center.Y - 50 * k;
        Enter();
        canvas.FillColor = ClayDark;
        canvas.FillPath(Belly(4));
        canvas.FillColor = Clay;
        canvas.FillPath(Belly(0));

        // Ô nhìn vào lòng chum
        canvas.RestoreState();
        var window = new PathF();
        window.AppendEllipse(20, 34, 60, 50);
        Enter(window);
        canvas.FillColor = Hollow;
        canvas.FillRectangle(18, 32, 64, 54);
        float level = IsUnlimited ? 1 : Math.Clamp(Level, 0, 1);
        if (level > 0)
        {
            float top = 84 - 46 * level;
            Fill(canvas, top - 3, IsLow ? DuskTop : SunTop, 0.5f);
            Fill(canvas, top, IsLow ? Dusk : Sun, 0);
        }

        canvas.RestoreState();
        Enter();
        canvas.StrokeColor = ClayLight;
        canvas.StrokeSize = 3;
        canvas.DrawEllipse(20, 34, 60, 50);

        // Miệng chum, sáng ở trên trái
        canvas.FillColor = ClayDark;
        canvas.FillRoundedRectangle(29, 12, 42, 13, 6);
        canvas.FillColor = ClayLight;
        canvas.FillRoundedRectangle(29, 9, 42, 11, 5.5f);
        canvas.StrokeColor = White.WithAlpha(0.55f);
        canvas.StrokeSize = 3.5f;
        var shine = new PathF(17, 55);
        shine.QuadTo(17, 40, 27, 32);
        canvas.DrawPath(shine);

        if (IsUnlimited) Infinity(canvas);
        canvas.RestoreState();

        void Enter(PathF? clip = null)
        {
            canvas.SaveState();
            if (clip is not null) canvas.ClipTo(clip, x, y, k);
            canvas.Translate(x, y);
            canvas.Scale(k, k);
            canvas.StrokeLineCap = LineCap.Round;
        }
    }

    private static PathF Belly(float drop)
    {
        var path = new PathF(35, 22 + drop);
        path.CurveTo(8, 32 + drop, 4, 74 + drop, 30, 92 + drop);
        path.LineTo(70, 92 + drop);
        path.CurveTo(96, 74 + drop, 92, 32 + drop, 65, 22 + drop);
        path.Close();
        return path;
    }

    private void Fill(ICanvas canvas, float top, Color color, float shift)
    {
        var path = new PathF(16, 90);
        for (int i = 0; i <= 16; i++) path.LineTo(16 + i * 4.25f, top + 1.8f * MathF.Sin((i / 8f + Wave * 2 + shift) * MathF.PI));
        path.LineTo(84, 90);
        path.Close();
        canvas.FillColor = color;
        canvas.FillPath(path);
    }

    private static void Infinity(ICanvas canvas)
    {
        var path = new PathF(50, 59);
        path.CurveTo(41, 45, 28, 48, 28, 59);
        path.CurveTo(28, 70, 41, 73, 50, 59);
        path.CurveTo(59, 45, 72, 48, 72, 59);
        path.CurveTo(72, 70, 59, 73, 50, 59);
        canvas.StrokeColor = Hollow;
        canvas.StrokeSize = 7;
        canvas.DrawPath(path);
    }
}

/// <summary>Một hạt nắng bay từ bình ra nút học.</summary>
internal sealed class SunDrop : IDrawable
{
    private static readonly Color Glow = Color.FromArgb("#FFC83D"), Core = Color.FromArgb("#FFF3C4");

    public void Draw(ICanvas canvas, RectF area)
    {
        float r = Math.Min(area.Width, area.Height) / 2;
        canvas.FillColor = Glow.WithAlpha(0.35f);
        canvas.FillCircle(area.Center, r);
        canvas.FillColor = Glow;
        canvas.FillCircle(area.Center, r * 0.68f);
        canvas.FillColor = Core;
        canvas.FillCircle(area.Center.X - r * 0.15f, area.Center.Y - r * 0.15f, r * 0.32f);
    }
}
