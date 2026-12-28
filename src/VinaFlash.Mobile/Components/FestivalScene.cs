using Microsoft.Maui.Graphics;

namespace VinaFlash.Mobile.Components;

public enum FestivalTheme { Winter, Tet, Generic }

/// <summary>
/// "Bức tranh lễ hội": khung cảnh 5 lớp vẽ trong hệ tọa độ 400 x 300 rồi co giãn phủ kín.
/// Lớp chưa đạt chỉ là bóng mờ; đủ 5 lớp thì cảnh chuyển động theo Phase.
/// Lớp vừa đạt sáng dần từ tâm theo Reveal. Màu và hình được giữ lại nên lúc vẽ không cấp phát bộ nhớ.
/// </summary>
public sealed class FestivalScene : IDrawable
{
    private const float W = 400, H = 300;

    public FestivalTheme Theme { get; set; }

    /// <summary>Số lớp đã sáng.</summary>
    public int Lit { get; set; }

    /// <summary>Số lớp sáng trước khi diễn; phần ngoài vòng sáng vẫn vẽ theo số này.</summary>
    public int LitBefore { get; set; }

    /// <summary>Vòng sáng lan từ tâm: 0 là chưa bắt đầu, 1 là đã phủ kín.</summary>
    public float Reveal { get; set; } = 1;

    public float Phase { get; set; }

    public void Draw(ICanvas canvas, RectF rect)
    {
        float scale = Math.Max(rect.Width / W, rect.Height / H);
        // Neo đáy cảnh, cắt bớt phần trời nếu khung thấp hơn
        float left = (rect.Width - W * scale) / 2, top = rect.Height - H * scale;
        Enter();
        if (Reveal < 1)
        {
            Scene(canvas, LitBefore);
            // Phần còn lại tối nhẹ để vòng sáng nổi lên
            canvas.FillColor = Dim;
            canvas.Alpha = Math.Min(1, Reveal * 5);
            canvas.FillRectangle(0, -200, W, 500);
            canvas.Alpha = 1;
            float radius = 260 * Reveal;
            _ring.Dispose();
            _ring = new PathF();
            _ring.AppendCircle(W / 2, 165, radius);
            canvas.RestoreState();
            Enter(_ring);
            Scene(canvas, Lit);
            canvas.RestoreState();
            Enter();
            canvas.StrokeColor = C("#FFF4C2");
            canvas.StrokeSize = 5 * (1 - Reveal);
            canvas.Alpha = 1 - Reveal;
            canvas.DrawCircle(W / 2, 165, radius);
            canvas.Alpha = 1;
        }
        else
        {
            Scene(canvas, Lit);
        }

        canvas.RestoreState();

        void Enter(PathF? clip = null)
        {
            canvas.SaveState();
            if (clip is not null) canvas.ClipTo(clip, left, top, scale);
            canvas.Translate(left, top);
            canvas.Scale(scale, scale);
        }
    }

    private void Scene(ICanvas canvas, int lit)
    {
        _shown = lit;
        if (Theme == FestivalTheme.Tet) DrawTet(canvas);
        else DrawWinter(canvas);
    }

    private static readonly Color Dim = Color.FromArgb("#66101B20");
    private static readonly Dictionary<string, Color> Colours = [];
    private static readonly PathF UnitTriangle = Polygon((0, 1), (0.5f, 0), (1, 1));
    private static readonly PathF UnitStar = Polygon([.. Enumerable.Range(0, 10).Select(i =>
    {
        float a = -MathF.PI / 2 + i * MathF.PI / 5, r = i % 2 == 0 ? 1 : 0.45f;
        return (MathF.Cos(a) * r, MathF.Sin(a) * r);
    })]);
    private static readonly (float X, float Y)[] NightStars = [(30, 40), (90, 20), (150, 55), (260, 30), (330, 60), (370, 25)];
    private static readonly (float X, float Y, float W)[] Houses = [(14, 150, 70), (92, 172, 56), (318, 158, 68)];
    private static readonly (float X, float Y)[] Lamps = [(232, 148), (265, 140), (224, 180), (258, 175), (282, 207), (218, 212), (250, 205)];
    private static readonly float[] Stalls = [30, 320];
    private static readonly (float X, float Y)[] Blossoms = [(22, 148), (36, 164), (56, 178), (88, 130), (76, 148), (104, 155), (60, 200), (92, 160), (30, 138)];
    private static readonly (float X, float Y, string Color)[] Fireworks = [(70, 60, "#FF4FA3"), (200, 30, "#FFD21F"), (290, 90, "#B76BFF")];

    private PathF _ring = new();
    private int _shown;

    private static Color C(string hex) => Colours.TryGetValue(hex, out var color) ? color : Colours[hex] = Color.FromArgb(hex);

    private bool On(int layer) => _shown >= layer;

    private void DrawWinter(ICanvas g)
    {
        Fill(g, "#14285A", 0, -200, W, 500);
        foreach (var (x, y) in NightStars)
        {
            Dot(g, "#8FA8E0", x, y, 1.8f);
        }

        Dot(g, "#FFF4C2", 345, 82, 18);
        Dot(g, "#14285A", 353, 76, 16);
        Dot(g, "#2F4A8A", 80, 330, 150);
        Dot(g, "#27407C", 330, 340, 160);

        // Nhà và cửa sổ (lớp 1)
        foreach (var (x, y, w) in Houses)
        {
            Fill(g, "#3B2F5C", x, y, w, 230 - y);
            Triangle(g, "#E8F1FF", x - 8, y + 2, x + w / 2, y - 34, x + w + 8, y + 2);
            string window = On(1) ? "#FFD25A" : "#251D3D";
            Fill(g, window, x + 10, y + 14, 14, 16);
            Fill(g, window, x + w - 24, y + 14, 14, 16);
            Fill(g, window, x + w / 2 - 7, y + 42, 14, 14);
        }

        Fill(g, "#E8F1FF", -20, 228, 440, 90);
        Dot(g, "#F6FAFF", 120, 300, 80);

        // Cây thông (lớp 3); chưa đạt thì chỉ là bóng
        string leaf = On(3) ? "#1F8A52" : "#33508F";
        Fill(g, On(3) ? "#7A4A26" : "#2B4278", 243, 222, 14, 18);
        Triangle(g, leaf, 195, 226, 250, 160, 305, 226);
        Triangle(g, leaf, 204, 188, 250, 126, 296, 188);
        Triangle(g, leaf, 214, 152, 250, 96, 286, 152);
        if (On(3))
        {
            for (int i = 0; i < Lamps.Length; i++)
            {
                string color = (i + (int)(Phase * 4)) % 3 == 0 ? "#FF5A5F" : (i + (int)(Phase * 4)) % 3 == 1 ? "#FFD25A" : "#6FD0FF";
                Dot(g, color, Lamps[i].X, Lamps[i].Y, 5);
            }
        }

        // Chợ đêm (lớp 4)
        foreach (float x in Stalls)
        {
            Fill(g, On(4) ? "#8A5A33" : "#C9D8F0", x, 222, 56, 30);
            for (int i = 0; i < 4; i++)
            {
                Triangle(g, On(4) ? (i % 2 == 0 ? "#E5393F" : "#FFFFFF") : "#B8CBEA",
                    x - 4 + i * 16, 222, x + 4 + i * 16, 205, x + 12 + i * 16, 222);
            }

            if (On(4)) Dot(g, "#FFD25A", x + 28, 232, 5);
        }

        // Ngôi sao (lớp 5)
        Star(g, On(5) ? "#FFD84D" : "#45609C", 250, 90, On(5) ? 17 + MathF.Sin(Phase * MathF.Tau) * 3 : 13);

        // Tuyết rơi (lớp 2)
        if (!On(2)) return;
        for (int i = 0; i < 46; i++)
        {
            float x = (i * 89) % 400 + MathF.Sin(Phase * MathF.Tau + i) * 4;
            float y = ((i * 53) % 290 + Phase * 290) % 290;
            Dot(g, "#FFFFFF", x, y, 1.5f + i % 3);
        }
    }

    private void DrawTet(ICanvas g)
    {
        Fill(g, On(1) ? "#8FD3FF" : "#4B5F83", 0, -200, W, 500);
        Dot(g, On(1) ? "#FFE27A" : "#7C8BAA", 340, 70, 26);

        // Nhà ba gian
        Fill(g, "#F3D9A4", 90, 130, 220, 100);
        Triangle(g, "#B5452F", 64, 136, 200, 62, 336, 136);
        Fill(g, "#8E3223", 78, 128, 244, 10);
        Fill(g, "#7A4A26", 172, 158, 56, 72);
        Fill(g, "#7A4A26", 108, 160, 36, 32);
        Fill(g, "#7A4A26", 256, 160, 36, 32);

        // Câu đối (lớp 3)
        string banner = On(3) ? "#D62828" : "#CDB58A";
        Fill(g, banner, 152, 150, 14, 76);
        Fill(g, banner, 234, 150, 14, 76);
        Fill(g, banner, 172, 142, 56, 12);
        if (On(3))
        {
            for (int i = 0; i < 4; i++)
            {
                Dot(g, "#FFD84D", 159, 162 + i * 17, 4);
                Dot(g, "#FFD84D", 241, 162 + i * 17, 4);
            }
        }

        // Sân (lớp 1: đã quét thì sạch, chưa quét còn lá rụng)
        Fill(g, On(1) ? "#E9B872" : "#9A8266", -20, 228, 440, 90);
        g.StrokeColor = C(On(1) ? "#D39B52" : "#836D54");
        g.StrokeSize = 2;
        for (int y = 244; y < 300; y += 18) g.DrawLine(-20, y, 420, y);
        if (!On(1))
        {
            for (int i = 0; i < 26; i++) Dot(g, "#6B5A2E", (i * 71) % 400, 236 + (i * 29) % 60, 3.5f);
        }

        // Cành mai (lớp 2)
        g.StrokeColor = C("#5A3A22");
        g.StrokeSize = 7;
        g.DrawLine(48, 240, 56, 180);
        g.DrawLine(56, 196, 22, 150);
        g.DrawLine(55, 184, 88, 132);
        g.DrawLine(70, 160, 104, 156);
        Fill(g, "#2F6DA8", 30, 234, 38, 26);
        foreach (var (x, y) in Blossoms)
        {
            if (!On(2))
            {
                Dot(g, "#7A5A3A", x, y, 3);
                continue;
            }

            for (int p = 0; p < 5; p++)
            {
                float a = p * MathF.Tau / 5;
                Dot(g, "#FFD21F", x + MathF.Cos(a) * 6, y + MathF.Sin(a) * 6, 5);
            }

            Dot(g, "#FF9600", x, y, 3);
        }

        // Nồi bánh chưng (lớp 4)
        g.FillColor = C(On(4) ? "#3D3D45" : "#8C7C68");
        g.FillRoundedRectangle(318, 214, 56, 40, 12);
        Fill(g, On(4) ? "#5A5A66" : "#9C8B76", 312, 210, 68, 9);
        if (On(4))
        {
            float flicker = MathF.Sin(Phase * MathF.Tau * 3) * 3;
            Triangle(g, "#FF7A00", 322, 268, 334, 248 - flicker, 346, 268);
            Triangle(g, "#FFC800", 342, 268, 356, 244 + flicker, 370, 268);
            for (int i = 0; i < 3; i++) Dot(g, "#FFFFFF", 336 + i * 10, 198 - (Phase * 30 + i * 10) % 30, 5);
        }

        // Pháo hoa (lớp 5)
        foreach (var (x, y, color) in Fireworks)
        {
            if (!On(5)) break;
            float r = 14 + (Phase + x / 400) % 1 * 22;
            for (int i = 0; i < 10; i++)
            {
                float a = i * MathF.Tau / 10;
                Dot(g, color, x + MathF.Cos(a) * r, y + MathF.Sin(a) * r, 3.5f);
            }
        }
    }

    private static void Fill(ICanvas g, string color, float x, float y, float w, float h)
    {
        g.FillColor = C(color);
        g.FillRectangle(x, y, w, h);
    }

    private static void Dot(ICanvas g, string color, float x, float y, float r)
    {
        g.FillColor = C(color);
        g.FillCircle(x, y, r);
    }

    /// <summary>Tam giác cân có đáy nằm ngang.</summary>
    private static void Triangle(ICanvas g, string color, float left, float bottom, float top, float topY, float right, float _) =>
        Shape(g, UnitTriangle, color, left, topY, right - left, bottom - topY);

    private static void Star(ICanvas g, string color, float cx, float cy, float r) => Shape(g, UnitStar, color, cx, cy, r, r);

    private static void Shape(ICanvas g, PathF unit, string color, float x, float y, float width, float height)
    {
        g.SaveState();
        g.Translate(x, y);
        g.Scale(width, height);
        g.FillColor = C(color);
        g.FillPath(unit);
        g.RestoreState();
    }

    private static PathF Polygon(params (float X, float Y)[] points)
    {
        var path = new PathF();
        path.MoveTo(points[0].X, points[0].Y);
        for (int i = 1; i < points.Length; i++) path.LineTo(points[i].X, points[i].Y);
        path.Close();
        return path;
    }
}
