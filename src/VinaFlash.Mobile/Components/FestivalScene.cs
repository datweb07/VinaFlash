using Microsoft.Maui.Graphics;

namespace VinaFlash.Mobile.Components;

public enum FestivalTheme { Winter, Tet, Generic }

/// <summary>
/// "Bức tranh lễ hội": khung cảnh 5 lớp vẽ trong hệ tọa độ 400 x 300 rồi co giãn phủ kín.
/// Lớp chưa đạt chỉ là bóng mờ; đủ 5 lớp thì cảnh chuyển động theo Phase.
/// </summary>
public sealed class FestivalScene : IDrawable
{
    private const float W = 400, H = 300;

    public FestivalTheme Theme { get; set; }

    public int Lit { get; set; }

    public float Phase { get; set; }

    public void Draw(ICanvas canvas, RectF rect)
    {
        float scale = Math.Max(rect.Width / W, rect.Height / H);
        canvas.SaveState();
        // Neo đáy cảnh, cắt bớt phần trời nếu khung thấp hơn
        canvas.Translate((rect.Width - W * scale) / 2, rect.Height - H * scale);
        canvas.Scale(scale, scale);
        if (Theme == FestivalTheme.Tet) DrawTet(canvas);
        else DrawWinter(canvas);
        canvas.RestoreState();
    }

    private static Color C(string hex) => Color.FromArgb(hex);

    private bool On(int layer) => Lit >= layer;

    private void DrawWinter(ICanvas g)
    {
        Fill(g, "#14285A", 0, -200, W, 500);
        foreach (var (x, y) in new[] { (30, 40), (90, 20), (150, 55), (260, 30), (330, 60), (370, 25) })
        {
            Dot(g, "#8FA8E0", x, y, 1.8f);
        }

        Dot(g, "#FFF4C2", 345, 82, 18);
        Dot(g, "#14285A", 353, 76, 16);
        Dot(g, "#2F4A8A", 80, 330, 150);
        Dot(g, "#27407C", 330, 340, 160);

        // Nhà và cửa sổ (lớp 1)
        foreach (var (x, y, w) in new[] { (14f, 150f, 70f), (92f, 172f, 56f), (318f, 158f, 68f) })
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
            var lamps = new[] { (232f, 148f), (265f, 140f), (224f, 180f), (258f, 175f), (282f, 207f), (218f, 212f), (250f, 205f) };
            for (int i = 0; i < lamps.Length; i++)
            {
                string color = (i + (int)(Phase * 4)) % 3 == 0 ? "#FF5A5F" : (i + (int)(Phase * 4)) % 3 == 1 ? "#FFD25A" : "#6FD0FF";
                Dot(g, color, lamps[i].Item1, lamps[i].Item2, 5);
            }
        }

        // Chợ đêm (lớp 4)
        foreach (var x in new[] { 30f, 320f })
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
        foreach (var (x, y) in new[] { (22, 148), (36, 164), (56, 178), (88, 130), (76, 148), (104, 155), (60, 200), (92, 160), (30, 138) })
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
        foreach (var (x, y, color) in new[] { (70f, 60f, "#FF4FA3"), (200f, 30f, "#FFD21F"), (290f, 90f, "#B76BFF") })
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

    private static void Triangle(ICanvas g, string color, float x1, float y1, float x2, float y2, float x3, float y3)
    {
        var path = new PathF();
        path.MoveTo(x1, y1);
        path.LineTo(x2, y2);
        path.LineTo(x3, y3);
        path.Close();
        g.FillColor = C(color);
        g.FillPath(path);
    }

    private static void Star(ICanvas g, string color, float cx, float cy, float r)
    {
        var path = new PathF();
        for (int i = 0; i < 10; i++)
        {
            float a = -MathF.PI / 2 + i * MathF.PI / 5;
            float radius = i % 2 == 0 ? r : r * 0.45f;
            var point = new PointF(cx + MathF.Cos(a) * radius, cy + MathF.Sin(a) * radius);
            if (i == 0) path.MoveTo(point);
            else path.LineTo(point);
        }

        path.Close();
        g.FillColor = C(color);
        g.FillPath(path);
    }
}

/// <summary>Mũ sự kiện vẽ đè lên ảnh Flashy (hệ tọa độ 120 x 120 của flashy_happy.svg).</summary>
public sealed class MascotHat : IDrawable
{
    public string HatKey { get; set; } = "none";

    public void Draw(ICanvas g, RectF rect)
    {
        float s = rect.Width / 120f;
        g.SaveState();
        g.Scale(s, s);
        if (HatKey.Contains("santa", StringComparison.OrdinalIgnoreCase))
        {
            var cap = new PathF();
            cap.MoveTo(30, 30);
            cap.QuadTo(48, -14, 98, 16);
            cap.LineTo(90, 32);
            cap.Close();
            g.FillColor = Color.FromArgb("#E5393F");
            g.FillPath(cap);
            g.FillColor = Colors.White;
            g.FillRoundedRectangle(26, 24, 68, 13, 6.5f);
            g.FillCircle(98, 18, 8);
        }
        else if (HatKey.Contains("tet", StringComparison.OrdinalIgnoreCase) || HatKey.Contains("khan", StringComparison.OrdinalIgnoreCase))
        {
            g.FillColor = Color.FromArgb("#B91C1C");
            g.FillRoundedRectangle(27, 12, 66, 25, 12);
            g.StrokeColor = Color.FromArgb("#FFC800");
            g.StrokeSize = 3;
            g.DrawLine(31, 19, 60, 27);
            g.DrawLine(60, 27, 89, 19);
        }

        g.RestoreState();
    }
}
