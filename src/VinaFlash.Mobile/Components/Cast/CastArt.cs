using VinaFlash.Application.Characters;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Tranh ba bạn đồng hành, vẽ bằng hình cơ bản trong khung 100 x 120 nên không cần file ảnh nào.
/// Ánh sáng từ trên trái như mọi nút trong app.
/// </summary>
internal sealed class CastArt : IDrawable
{
    private static readonly Color Ink = Color.FromArgb("#2B2A33"), White = Color.FromArgb("#FFFFFF"), Blush = Color.FromArgb("#FF9FA8"), Tongue = Color.FromArgb("#E8606B");

    public CastMember Who { get; set; } = Cast.Nghe;
    public CastMood Mood { get; set; }

    /// <summary>0 là ngậm, 1 là mở hết.</summary>
    public float Mouth { get; set; }

    /// <summary>0 là mở mắt, 1 là nhắm.</summary>
    public float Blink { get; set; }

    public void Draw(ICanvas canvas, RectF area)
    {
        float k = Math.Min(area.Width / 100, area.Height / 120);
        if (k <= 0) return;
        canvas.SaveState();
        canvas.Translate(area.Center.X - 50 * k, area.Bottom - 120 * k);
        canvas.Scale(k, k);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;
        canvas.FillColor = Ink.WithAlpha(0.12f);
        Oval(canvas, 50, 116, 25, 3.5f);
        if (Who == Cast.Com) Frog(canvas);
        else if (Who == Cast.Co) Stork(canvas);
        else Buffalo(canvas);
        canvas.RestoreState();
    }

    // ---------------------------------------------------------------- Nghé

    private void Buffalo(ICanvas c)
    {
        Color skin = Color.FromArgb("#74839A"), dark = Color.FromArgb("#5B687D"), light = Color.FromArgb("#93A2B8"), muzzle = Color.FromArgb("#DCC7BB");
        c.FillColor = dark;
        c.FillRoundedRectangle(33, 100, 12, 15, 5);
        c.FillRoundedRectangle(55, 100, 12, 15, 5);
        c.FillColor = skin;
        Oval(c, 50, 90, 24, 21);
        c.FillColor = light;
        Oval(c, 50, 94, 15, 14);
        Arms(c, skin, 28, 72, 86);

        // Khăn rằn: nền trắng, kẻ ô đỏ
        c.FillColor = White;
        c.FillRoundedRectangle(29, 67, 42, 11, 5);
        c.FillRoundedRectangle(56, 73, 11, 19, 4);
        c.StrokeColor = Color.FromArgb("#D8434E");
        c.StrokeSize = 1.8f;
        for (float x = 34; x < 70; x += 6) c.DrawLine(x, 68.5f, x, 76.5f);
        c.DrawLine(31, 72.5f, 69, 72.5f);
        for (float y = 80; y < 92; y += 4) c.DrawLine(57.5f, y, 65.5f, y);
        c.DrawLine(61.5f, 78, 61.5f, 90.5f);

        Head(c, 50, 66, () =>
        {
            c.StrokeColor = Color.FromArgb("#EADFC8");
            c.StrokeSize = 6;
            Curve(c, 33, 27, 19, 24, 21, 10);
            Curve(c, 67, 27, 81, 24, 79, 10);
            float ear = Mood == CastMood.Listen ? -8 : 0;
            c.FillColor = dark;
            Oval(c, 19, 40 + ear, 10, 6);
            Oval(c, 81, 40 + ear, 10, 6);
            c.FillColor = Blush;
            Oval(c, 18, 40 + ear, 5, 3);
            Oval(c, 82, 40 + ear, 5, 3);
            c.FillColor = skin;
            Oval(c, 50, 42, 28, 25);
            c.FillColor = light.WithAlpha(0.6f);
            Oval(c, 40, 28, 10, 5);
            c.FillColor = muzzle;
            Oval(c, 50, 55, 19, 12.5f);
            c.FillColor = dark;
            Oval(c, 43.5f, 50.5f, 2.4f, 1.8f);
            Oval(c, 56.5f, 50.5f, 2.4f, 1.8f);
            Eyes(c, 39, 61, 38, 4.6f);
            Lips(c, 50, 58.5f, 8);
        });
    }

    // ---------------------------------------------------------------- Cốm

    private void Frog(ICanvas c)
    {
        Color skin = Color.FromArgb("#7CC95A"), dark = Color.FromArgb("#57A53B"), belly = Color.FromArgb("#EAF7CF"), leaf = Color.FromArgb("#2F8F5B");
        c.FillColor = dark;
        Oval(c, 33, 112, 12, 5);
        Oval(c, 67, 112, 12, 5);
        c.FillColor = skin;
        Oval(c, 50, 92, 22, 22);
        c.FillColor = belly;
        Oval(c, 50, 95, 14, 16);
        Arms(c, skin, 30, 70, 86);
        Head(c, 50, 74, () =>
        {
            c.FillColor = skin;
            Oval(c, 33, 36, 12, 12);
            Oval(c, 67, 36, 12, 12);
            Oval(c, 50, 53, 31, 21);
            c.FillColor = Blush.WithAlpha(0.75f);
            Oval(c, 27, 57, 5, 3.4f);
            Oval(c, 73, 57, 5, 3.4f);
            c.FillColor = White;
            Oval(c, 33, 36, 8.6f, 8.6f);
            Oval(c, 67, 36, 8.6f, 8.6f);
            Eyes(c, 33, 67, 36.5f, 5, lid: skin);
            Lips(c, 50, 57, 14);

            // Lá sen che đầu, cuống cong lên
            c.StrokeColor = dark;
            c.StrokeSize = 3;
            Curve(c, 50, 18, 52, 11, 58, 8);
            c.FillColor = leaf;
            var hat = new PathF(17, 25);
            hat.CurveTo(26, 10, 74, 10, 83, 25);
            hat.CurveTo(74, 23, 70, 29, 62, 25);
            hat.CurveTo(56, 23, 50, 29, 42, 25);
            hat.CurveTo(34, 23, 28, 29, 17, 25);
            hat.Close();
            c.FillPath(hat);
            c.StrokeColor = Color.FromArgb("#8FD6A6");
            c.StrokeSize = 1.4f;
            c.DrawLine(50, 17, 34, 22);
            c.DrawLine(50, 17, 50, 23);
            c.DrawLine(50, 17, 66, 22);
        });
    }

    // ---------------------------------------------------------------- Bác Cò

    private void Stork(ICanvas c)
    {
        Color feather = Color.FromArgb("#F7F7F2"), shade = Color.FromArgb("#D5DBE3"), beak = Color.FromArgb("#F2933A"), straw = Color.FromArgb("#EBCB87"), strawDark = Color.FromArgb("#C99F52");
        c.StrokeColor = beak;
        c.StrokeSize = 3.4f;
        c.DrawLine(43, 100, 43, 115);
        c.DrawLine(57, 100, 57, 115);
        c.DrawLine(43, 115, 37, 115);
        c.DrawLine(57, 115, 63, 115);
        c.FillColor = shade;
        Oval(c, 50, 87, 23, 21);
        c.FillColor = feather;
        Oval(c, 49, 85, 21, 19);
        c.FillColor = Color.FromArgb("#4A5568");
        Oval(c, 29, 92, 5, 11);
        Oval(c, 71, 92, 5, 11);
        c.StrokeColor = shade;
        c.StrokeSize = 17;
        c.DrawLine(50, 60, 50, 76);
        c.StrokeColor = feather;
        c.StrokeSize = 14.5f;
        c.DrawLine(49.5f, 60, 49.5f, 76);
        Head(c, 50, 66, () =>
        {
            c.FillColor = shade;
            Oval(c, 50, 47, 21, 20);
            c.FillColor = feather;
            Oval(c, 49, 46, 20, 18.5f);

            float open = 7 * Mouth;
            c.FillColor = Color.FromArgb("#D97A23");
            Triangle(c, 43, 56, 57, 56, 50, 72 + open);
            if (open > 0.5f)
            {
                c.FillColor = Tongue;
                Triangle(c, 45, 56, 55, 56, 50, 64 + open);
            }

            c.FillColor = beak;
            Triangle(c, 41, 53, 59, 53, 50, 70 - open * 0.3f);
            c.FillColor = Blush.WithAlpha(0.6f);
            Oval(c, 34, 54, 4, 2.6f);
            Oval(c, 66, 54, 4, 2.6f);
            Eyes(c, 41, 59, 45, 3.6f);
            c.StrokeColor = Ink;
            c.StrokeSize = 1.7f;
            c.DrawCircle(41, 45, 7.4f);
            c.DrawCircle(59, 45, 7.4f);
            c.DrawLine(48.4f, 45, 51.6f, 45);

            // Nón lá: mặt sáng bên trái, vành sẫm
            c.FillColor = straw;
            Triangle(c, 14, 35, 86, 35, 50, 6);
            c.FillColor = strawDark.WithAlpha(0.45f);
            Triangle(c, 52, 35, 86, 35, 50, 6);
            c.StrokeColor = strawDark;
            c.StrokeSize = 1.3f;
            c.DrawLine(26.5f, 25, 73.5f, 25);
            c.DrawLine(36, 17.3f, 64, 17.3f);
            c.StrokeSize = 2.6f;
            c.DrawLine(15, 35, 85, 35);
        });
    }

    // ---------------------------------------------------------------- Bộ phận chung

    /// <summary>Đầu nghiêng theo tâm trạng, quanh chỗ cổ.</summary>
    private void Head(ICanvas c, float x, float y, Action draw)
    {
        c.SaveState();
        c.Rotate(Mood switch { CastMood.Listen => 8, CastMood.Think => -6, CastMood.Sad => 4, _ => 0 }, x, y);
        if (Mood == CastMood.Sad) c.Translate(0, 2);
        draw();
        c.RestoreState();
    }

    /// <summary>Vui thì giơ hai tay, nghĩ thì một tay chống cằm.</summary>
    private void Arms(ICanvas c, Color skin, float left, float right, float y)
    {
        c.StrokeColor = skin;
        c.StrokeSize = 7.5f;
        if (Mood == CastMood.Happy)
        {
            Curve(c, left, y, left - 11, y - 3, left - 14, y - 17);
            Curve(c, right, y, right + 11, y - 3, right + 14, y - 17);
            return;
        }

        Curve(c, left, y, left - 8, y + 5, left - 5, y + 14);
        if (Mood == CastMood.Think) Curve(c, right, y, right + 9, y - 3, right - 6, y - 13);
        else Curve(c, right, y, right + 8, y + 5, right + 5, y + 14);
    }

    private void Eyes(ICanvas c, float left, float right, float y, float size, Color? lid = null)
    {
        c.StrokeColor = Ink;
        c.StrokeSize = 2.6f;
        foreach (float x in new[] { left, right })
        {
            if (Mood == CastMood.Happy)
            {
                Curve(c, x - size, y + 1.5f, x, y - size * 1.1f, x + size, y + 1.5f);
                continue;
            }

            if (Blink > 0.85f)
            {
                if (lid is not null)
                {
                    c.FillColor = lid;
                    Oval(c, x, y, size + 4, size + 4);
                }

                c.DrawLine(x - size, y, x + size, y);
                continue;
            }

            float up = Mood == CastMood.Think ? -1.8f : 0, tall = size * (1 - Blink);
            c.FillColor = Ink;
            Oval(c, x, y + up, size * 0.86f, tall);
            c.FillColor = White;
            Oval(c, x - size * 0.28f, y + up - tall * 0.36f, size * 0.3f, tall * 0.3f);
        }

        if (Mood != CastMood.Sad) return;
        c.StrokeSize = 2.2f;
        c.DrawLine(left - size, y - size - 2, left + size * 0.7f, y - size - 5);
        c.DrawLine(right + size, y - size - 2, right - size * 0.7f, y - size - 5);
    }

    private void Lips(ICanvas c, float x, float y, float half)
    {
        if (Mouth > 0.08f)
        {
            float tall = 1.5f + 5.5f * Mouth, wide = half * (0.75f - 0.15f * Mouth);
            c.FillColor = Ink;
            Oval(c, x, y + tall * 0.6f, wide, tall);
            c.FillColor = Tongue;
            Oval(c, x, y + tall * 1.05f, wide * 0.6f, tall * 0.42f);
            return;
        }

        c.StrokeColor = Ink;
        c.StrokeSize = 2.2f;
        float bend = Mood switch { CastMood.Sad => -3.4f, CastMood.Happy => 7, CastMood.Think => 0.6f, _ => 4 };
        Curve(c, x - half, bend < 0 ? y + 3 : y, x, y + bend * 1.3f, x + half, bend < 0 ? y + 3 : y);
    }

    private static void Oval(ICanvas c, float x, float y, float rx, float ry) => c.FillEllipse(x - rx, y - ry, rx * 2, ry * 2);

    private static void Triangle(ICanvas c, float x1, float y1, float x2, float y2, float x3, float y3)
    {
        var path = new PathF(x1, y1);
        path.LineTo(x2, y2);
        path.LineTo(x3, y3);
        path.Close();
        c.FillPath(path);
    }

    private static void Curve(ICanvas c, float x1, float y1, float bendX, float bendY, float x2, float y2)
    {
        var path = new PathF(x1, y1);
        path.QuadTo(bendX, bendY, x2, y2);
        c.DrawPath(path);
    }
}
