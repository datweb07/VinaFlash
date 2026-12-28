using VinaFlash.Application.Learner.Pair;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.Views;

/// <summary>Vẽ một bức tranh của trò Hai người một máy bằng hình khối đơn giản. Khung chuẩn 200 x 150, phóng theo chỗ có.</summary>
public sealed class PairPicture : GraphicsView, IDrawable
{
    private readonly Scene _scene;

    /// <param name="spoken">Nằm trong một nút thì nút đã đọc lời tả, tranh đọc thêm là nghe hai lần.</param>
    public PairPicture(Scene scene, double width, bool spoken = true)
    {
        _scene = scene;
        Drawable = this;
        WidthRequest = width;
        HeightRequest = width * 0.75;
        InputTransparent = true;
        if (spoken) SemanticProperties.SetDescription(this, PairGame.Vietnamese(scene));
        else AutomationProperties.SetIsInAccessibleTree(this, false);
    }

    private static Color Ink(string key) => ThemeTokenHelper.Get(key);

    public void Draw(ICanvas canvas, RectF area)
    {
        float scale = Math.Min(area.Width / 200, area.Height / 150);
        canvas.SaveState();
        var frame = new PathF();
        frame.AppendRoundedRectangle(0, 0, 200 * scale, 150 * scale, 12 * scale);
        canvas.ClipPath(frame);
        canvas.Scale(scale, scale);
        Sky(canvas);
        canvas.FillColor = Ink("PrimaryLight");
        canvas.FillRectangle(0, 112, 200, 38);
        Tree(canvas, _scene.Tree == 0 ? 28 : 172);
        House(canvas);
        Animal(canvas);
        Balloons(canvas);
        canvas.RestoreState();
        // Tranh ban đêm trùng màu nền tối của app nên cần một đường viền
        canvas.StrokeColor = ThemeTokenHelper.Themed("Border");
        canvas.StrokeSize = 2;
        canvas.DrawRoundedRectangle(1, 1, 200 * scale - 2, 150 * scale - 2, 12 * scale);
    }

    private void Sky(ICanvas canvas)
    {
        canvas.FillColor = Ink(_scene.Sky switch { 0 => "SecondarySoftLight", 1 => "BorderLight", _ => "CelebrationScrimColor" });
        canvas.FillRectangle(0, 0, 200, 150);
        if (_scene.Sky == 0)
        {
            canvas.FillColor = Ink("GoldLight");
            canvas.FillCircle(100, 22, 14);
            canvas.StrokeColor = Ink("GoldLight");
            canvas.StrokeSize = 3;
            for (int i = 0; i < 8; i++)
            {
                float x = MathF.Cos(i * MathF.PI / 4), y = MathF.Sin(i * MathF.PI / 4);
                canvas.DrawLine(100 + x * 18, 22 + y * 18, 100 + x * 23, 22 + y * 23);
            }
        }
        else if (_scene.Sky == 1)
        {
            canvas.FillColor = Ink("DisabledLight");
            canvas.FillCircle(88, 22, 11);
            canvas.FillCircle(102, 17, 13);
            canvas.FillCircle(115, 23, 10);
            canvas.StrokeColor = Ink("SecondaryLight");
            canvas.StrokeSize = 3;
            for (int i = 0; i < 9; i++) canvas.DrawLine(12 + i * 22, 38 + i % 3 * 9, 8 + i * 22, 50 + i % 3 * 9);
        }
        else
        {
            canvas.FillColor = Ink("OnColor");
            canvas.FillCircle(100, 22, 13);
            canvas.FillColor = Ink("CelebrationScrimColor");
            canvas.FillCircle(106, 18, 11);
            canvas.FillColor = Ink("GoldLight");
            foreach (var (x, y) in new[] { (20f, 18f), (60f, 34f), (140f, 14f), (182f, 30f) }) canvas.FillCircle(x, y, 2);
        }
    }

    private static void Tree(ICanvas canvas, float x)
    {
        canvas.FillColor = Ink("WarningTextLight");
        canvas.FillRectangle(x - 5, 88, 10, 32);
        canvas.FillColor = Ink("PrimaryShadowLight");
        canvas.FillCircle(x, 74, 20);
        canvas.FillCircle(x - 10, 86, 13);
        canvas.FillCircle(x + 10, 86, 13);
    }

    private void House(ICanvas canvas)
    {
        canvas.FillColor = Ink(_scene.House switch { 0 => "ErrorLight", 1 => "SecondaryLight", _ => "GoldLight" });
        canvas.FillRectangle(70, 72, 60, 48);
        var roof = new PathF(62, 74);
        roof.LineTo(100, 46);
        roof.LineTo(138, 74);
        roof.Close();
        canvas.FillColor = Ink("TextPrimaryLight");
        canvas.FillPath(roof);
        canvas.FillColor = Ink("OnColor");
        canvas.FillRectangle(77, 82, 15, 14);
        canvas.FillRectangle(108, 82, 15, 14);
        canvas.FillColor = Ink("WarningTextLight");
        canvas.FillRectangle(93, 98, 14, 22);
    }

    private void Animal(ICanvas canvas)
    {
        // Đứng ở phía không có cây cho dễ nhìn
        float x = _scene.Tree == 0 ? 158 : 40;
        if (_scene.Animal == 2)
        {
            canvas.FillColor = Ink("AchievementLight");
            canvas.FillEllipse(x - 14, 116, 26, 17);
            canvas.FillCircle(x + 11, 114, 8);
            var beak = new PathF(x + 18, 111);
            beak.LineTo(x + 27, 115);
            beak.LineTo(x + 18, 118);
            beak.Close();
            canvas.FillColor = Ink("WarningLight");
            canvas.FillPath(beak);
            canvas.FillRectangle(x - 4, 132, 2, 8);
            canvas.FillRectangle(x + 3, 132, 2, 8);
            Eye(canvas, x + 13, 112);
            return;
        }

        bool cat = _scene.Animal == 0;
        canvas.FillColor = Ink(cat ? "WarningLight" : "WarningTextLight");
        canvas.FillEllipse(x - 18, 117, 32, 17);
        foreach (float leg in new[] { -13f, -6f, 4f, 10f }) canvas.FillRectangle(x + leg, 128, 4, 13);
        canvas.FillCircle(x + 14, 113, 10);
        if (cat)
        {
            foreach (float side in new[] { 5f, 16f })
            {
                var ear = new PathF(x + side, 108);
                ear.LineTo(x + side + 3, 96);
                ear.LineTo(x + side + 8, 106);
                ear.Close();
                canvas.FillPath(ear);
            }

            canvas.StrokeColor = Ink("WarningLight");
            canvas.StrokeSize = 4;
            canvas.StrokeLineCap = LineCap.Round;
            canvas.DrawLine(x - 17, 122, x - 25, 106);
        }
        else
        {
            canvas.FillColor = Ink("TextPrimaryLight");
            canvas.FillEllipse(x + 2, 106, 7, 16);
            canvas.FillEllipse(x + 20, 106, 7, 16);
            canvas.FillCircle(x + 15, 118, 3);
        }

        Eye(canvas, x + 11, 111);
        Eye(canvas, x + 18, 111);
    }

    private static void Eye(ICanvas canvas, float x, float y)
    {
        canvas.FillColor = Ink("OnGold");
        canvas.FillCircle(x, y, 1.6f);
    }

    private void Balloons(ICanvas canvas)
    {
        string[] colors = ["AchievementLight", "ErrorLight", "WarningLight"];
        float x = _scene.Tree == 0 ? 142 : 22;
        for (int i = 0; i <= _scene.Balloons; i++)
        {
            float at = x + i * 18, top = 44 + i % 2 * 10;
            canvas.StrokeColor = Ink("DisabledLight");
            canvas.StrokeSize = 1.5f;
            canvas.DrawLine(at, top + 10, at, top + 32);
            canvas.FillColor = Ink(colors[i]);
            canvas.FillEllipse(at - 8, top - 10, 16, 20);
        }
    }
}
