using VinaFlash.Application.AiTutor;

namespace VinaFlash.Mobile.Components;

/// <summary>Tư thế của Bông ở một khung hình. Các góc tính bằng độ, khoảng cách tính theo lưới của khuôn mặt.</summary>
internal struct BongPose
{
    /// <summary>Nghiêng đầu.</summary>
    public float Tilt;
    /// <summary>Đầu nhô lên hay cúi xuống; dương là xuống.</summary>
    public float Drop;
    public float LookX, LookY;
    /// <summary>Cả người nhún.</summary>
    public float Bounce;
    /// <summary>Tay trái, tay phải giơ lên: 0 là buông, 1 là giơ cao.</summary>
    public float LeftArm, RightArm;
    /// <summary>Đốm sáng trên ăng ten, 0 tới 1.</summary>
    public float Glow;
}

/// <summary>
/// Tranh Bông: đầu, thân, tay, ăng ten và 22 nét mặt chuyển từ robot thật (robot/bieu_cam.py).
/// Nét mặt vẽ trên lưới 128 x 64 bằng công thức nên mượt ở mọi cỡ; mắt ở x 38 và 90, miệng ở y 50.
/// </summary>
internal sealed class BongArt : IDrawable
{
    private const float LeftEye = 38, RightEye = 90, EyeY = 26, MouthY = 50, Middle = 64;

    // Khung tranh theo lưới khuôn mặt, đủ chỗ cho ăng ten, tay và nốt nhạc bay bên ngoài đầu
    private const float BoxX = -26, BoxY = -52, BoxWidth = 180, BoxHeight = 190;

    private static readonly Color Lit = Color.FromArgb("#62EEF5"), Dim = Color.FromArgb("#2C9DB5"), Cheek = Color.FromArgb("#1C6478"), Screen = Color.FromArgb("#0F2434"),
        Tear = Color.FromArgb("#58B4F2"), Cake = Color.FromArgb("#E9B07A"), Low = Color.FromArgb("#F0705A"), Line = Color.FromArgb("#1D4560"),
        White = Color.FromArgb("#F7FBFD"), Shade = Color.FromArgb("#C9DCE6"), Ear = Color.FromArgb("#5DBAD3"), Shine = Color.FromArgb("#4A6072"), OnDark = Color.FromArgb("#78D6FF");

    private ICanvas _c = null!;
    private float _t;

    public BongFace Face { get; set; } = BongFace.Wait;
    public BongPose Pose;

    /// <summary>Đồng hồ của nét mặt, giây.</summary>
    public double Time { get; set; }

    /// <summary>Miệng đang nói mở bao nhiêu; null là không nói, miệng theo nét mặt.</summary>
    public double? Mouth { get; set; }

    /// <summary>Lúc đổi nét mặt, màn hình khép lại như chớp mắt: 0 là mở hết, 1 là khép.</summary>
    public float Shut { get; set; }

    /// <summary>Nền tối: những hình vẽ bên ngoài đầu phải sáng lên mới thấy.</summary>
    public bool IsDark { get; set; }

    public void Draw(ICanvas canvas, RectF area)
    {
        float k = Math.Min(area.Width / BoxWidth, area.Height / BoxHeight);
        if (k <= 0) return;
        (_c, _t) = (canvas, (float)Time);
        canvas.SaveState();
        canvas.Translate(area.Center.X - (BoxX + BoxWidth / 2) * k, area.Center.Y - (BoxY + BoxHeight / 2) * k);
        canvas.Scale(k, k);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;

        canvas.FillColor = Colors.Black.WithAlpha(IsDark ? 0.35f : 0.1f);
        Oval(Middle, 133, 36 - Pose.Bounce * 1.5f, 3.6f);
        canvas.Translate(0, -Pose.Bounce);
        Body();

        canvas.SaveState();
        canvas.Translate(0, Pose.Drop);
        canvas.Rotate(Pose.Tilt, Middle, 92);
        Head();
        // Có hình ở góc đầu thì mắt chỉ liếc nhẹ, kẻo đè lên nhau
        canvas.Translate(Pose.LookX, Pose.LookY);
        if (Shut > 0.01f)
        {
            canvas.Translate(0, 34 * Shut);
            canvas.Scale(1, Math.Max(0.03f, 1 - Shut));
        }

        Feature();
        canvas.RestoreState();

        canvas.SaveState();
        canvas.Translate(0, Pose.Drop);
        Outside();
        canvas.RestoreState();
        canvas.RestoreState();
    }

    // ---------------------------------------------------------------- Người

    private void Body()
    {
        Arm(-1, Pose.LeftArm);
        Arm(1, Pose.RightArm);
        Fill(Line, Pill(Middle, 108, 33.5f, 25.5f));
        Fill(Shade, Pill(Middle, 108, 31.5f, 23.5f));
        Fill(White, Pill(Middle, 106.6f, 31, 21.8f));
        // Đèn ngực
        Fill(Line, Pill(Middle, 111, 13, 8.6f));
        Fill(Screen, Pill(Middle, 111, 11.6f, 7.2f));
        _c.FillColor = Lit.WithAlpha(0.35f + 0.65f * Math.Clamp(Pose.Glow, 0, 1));
        Heart(Middle, 111.4f, 4.6f);
    }

    private void Arm(int side, float lift)
    {
        // Vai ở cạnh thân, tay quay từ buông xuôi tới giơ cao
        double angle = (72 - 98 * Math.Clamp(lift, 0, 1)) * Math.PI / 180;
        float x = Middle + side * 30, y = 99, hx = x + side * (float)Math.Cos(angle) * 17, hy = y + (float)Math.Sin(angle) * 17;
        Stroke(Line, 12.5f, x, y, hx, hy);
        Stroke(White, 9, x, y, hx, hy);
        _c.FillColor = Line;
        Oval(hx, hy, 7.4f, 7.4f);
        _c.FillColor = Ear;
        Oval(hx, hy, 5.7f, 5.7f);
    }

    private void Head()
    {
        // Ăng ten
        Stroke(Line, 4, Middle, -24, Middle, -38);
        float glow = Math.Clamp(Pose.Glow, 0, 1);
        if (glow > 0.02f)
        {
            _c.FillColor = Lit.WithAlpha(0.28f * glow);
            Oval(Middle, -42, 7 + 6 * glow, 7 + 6 * glow);
        }

        _c.FillColor = Line;
        Oval(Middle, -42, 6.8f, 6.8f);
        _c.FillColor = Blend(Ear, Lit, glow);
        Oval(Middle, -42, 5.2f, 5.2f);

        for (int side = -1; side <= 1; side += 2)
        {
            Fill(Line, Pill(Middle + side * 70, 33, 9.4f, 21.5f));
            Fill(Ear, Pill(Middle + side * 70, 33, 7.6f, 19.7f));
        }

        Fill(Line, Pill(Middle, 33, 71.5f, 56.4f));
        Fill(Shade, Pill(Middle, 33, 69.7f, 54.5f));
        Fill(White, Pill(Middle, 31.2f, 68.2f, 52.1f));
        _c.FillColor = Line;
        _c.FillRoundedRectangle(41.3f, -22.4f, 45.4f, 7.9f, 3.9f);
        _c.FillColor = Ear;
        _c.FillRoundedRectangle(42.8f, -20.9f, 42.4f, 4.9f, 2.4f);
        Fill(Line, Pill(Middle, 33, 58.2f, 40.9f));
        Fill(Screen, Pill(Middle, 33, 56.6f, 39.4f));
        Arc(Shine, 3, 33, 18.6f, 17.4f, 17.6f, 198, 252);
    }

    // ---------------------------------------------------------------- Nét mặt

    private void Feature()
    {
        switch (Face)
        {
            case BongFace.Listen: Wait(18); break;
            case BongFace.Happy:
                Both(x => SmileEye(x));
                Blush();
                Lips(() => Grin(7, 9));
                break;
            case BongFace.Excited:
                Both(x => Star(x, EyeY, 15 + 2 * Sin(8)));
                Star(18, 38, 4 + 2 * Sin(6));
                Star(110, 12, 4 + 2 * Sin(6, 2));
                Star(110, 40, 4 + 2 * Sin(6, 4));
                Lips(() => Grin());
                break;
            case BongFace.Love:
                _c.FillColor = Lit;
                Both(x => Heart(x, EyeY, 14 + 2 * Math.Max(0, Sin(6))));
                Lips(() => Smile());
                break;
            case BongFace.Wink:
                RoundEye(LeftEye);
                if (_t % 3 < 2.4f) Curve(Lit, 3.5f, RightEye + 11, EyeY - 6, RightEye - 10, EyeY + 1, RightEye + 11, EyeY + 5);
                else RoundEye(RightEye);
                Lips(() => Smile());
                break;
            case BongFace.Laugh:
                float shake = EyeY + 1.5f * Sin(14);
                Sides((x, s) => Curve(Lit, 4, x - 10 * s, shake - 8, x + 9 * s, shake, x - 10 * s, shake + 8));
                Lips(() => Grin(13, 13));
                break;
            case BongFace.Shy:
                Sides((x, s) =>
                {
                    SmileEye(x, EyeY + 2);
                    Curve(Lit, 2.5f, x - 9 * s, 13, x + 4 * s, 8);
                });
                Blush(lines: true);
                Lips(() => Smile(6, 5));
                break;
            case BongFace.Proud:
                Both(x =>
                {
                    HalfEye(x);
                    Dot(Screen, x + 3, EyeY + 4, 2.5f, 3);
                });
                Curve(Lit, 2.5f, LeftEye - 8, 14, LeftEye + 8, 17);
                Arc(Lit, 2.5f, RightEye, 17 - 1.5f * Math.Abs(Sin(2)), 10, 6, 210, 330);
                Lips(() => Curve(Lit, 3, 56, 51, 62, 53, 68, 51, 73, 46));
                break;
            case BongFace.Sing:
                Both(x => SmileEye(x));
                Grin(7, 7 + 5 * (Mouth is { } sung ? (float)sung : Math.Abs(Sin(5))));
                break;
            case BongFace.Sad:
                Sides((x, s) =>
                {
                    Dot(Lit, x, EyeY + 2, 10, 11);
                    Shape(Screen, x - 14 * s, 28, x + 14 * s, 14, x + 14 * s, 8, x - 14 * s, 8);
                    Curve(Lit, 3, x - 11 * s, 17, x + 7 * s, 8);
                    Drop(x - 9 * s, 42 + 14 * (_t * 0.7f % 1));
                });
                Lips(() => Pout());
                break;
            case BongFace.Cry:
                Sides((x, s) =>
                {
                    ShutEye(x, EyeY - 4);
                    float wide = 5 + Sin(10);
                    Shape(Tear, x - wide, 27, x + wide, 27, x + wide + 2, 64, x - wide - 2, 64);
                    for (int i = 0; i < 2; i++)
                    {
                        float y = 30 + 26 * ((_t * 1.5f + i / 2f) % 1);
                        Curve(Lit, 1.5f, x - 2 + 4 * i, y, x - 2 + 4 * i, y + 5);
                    }

                    Drop(x - 15 * s, 38 + 12 * (_t * 1.3f % 1), 2);
                });
                Lips(() => Wave(MouthY + 1, 9));
                break;
            case BongFace.Scared:
                float tremble = 0.8f * Sin(40);
                Sides((x, s) =>
                {
                    WideEye(x + tremble, EyeY, 12, 2);
                    Arc(Lit, 1.5f, x + tremble, EyeY, 17, 17, s > 0 ? 150 : -20, s > 0 ? 200 : 30);
                });
                Drop(111, 12 + 5 * (_t * 0.8f % 1));
                Lips(() => Shape(Lit, 54, 55, 57, 46, 64, 44, 71, 46, 74, 55, 69, 53, 64, 56, 59, 53));
                break;
            case BongFace.Surprised:
                Both(x =>
                {
                    WideEye(x, EyeY + 2, 13 + Sin(10), 4);
                    Arc(Lit, 2.5f, x, 13, 9, 7, 220, 320);
                });
                Lips(() => Hole(6, 9, 2));
                break;
            case BongFace.Angry:
                Sides((x, s) => FierceEye(x, s, EyeY + 2));
                Lips(() => Shape(Lit, 53, 57, 57, 49, 64, 46, 71, 49, 75, 57, 64, 54));
                break;
            case BongFace.Furious:
                float rage = Sin(45);
                Sides((x, s) => FierceEye(x + 3 * s + rage, s, EyeY + 4));
                Curve(Lit, 2, Middle + rage, 14, Middle + rage, 20);
                Lips(() => Pout(11, 9));
                break;
            case BongFace.Dizzy:
                Sides((x, s) =>
                {
                    var spiral = new PathF();
                    for (int i = 0; i < 54; i++)
                    {
                        double a = s * i * 0.3 + _t * 5;
                        float px = x + i * 0.27f * (float)Math.Cos(a), py = EyeY + i * 0.27f * (float)Math.Sin(a);
                        if (i == 0) spiral.MoveTo(px, py);
                        else spiral.LineTo(px, py);
                    }

                    Draw(Lit, 2.2f, spiral);
                });
                Lips(() => Wave(MouthY + 3, 12));
                break;
            case BongFace.Bored:
                float bored = 4 * Sin(0.8f);
                Both(x =>
                {
                    HalfEye(x);
                    Dot(Screen, x + bored, EyeY + 4, 2.5f, 3);
                });
                Lips(() => Curve(Lit, 3, 57, 51, 71, 51));
                break;
            case BongFace.Sleepy:
                Both(x => ShutEye(x));
                Lips(() => Dot(Lit, Middle, MouthY, 4, 2 + 0.9f * Sin(1.5f)));
                break;
            case BongFace.Think:
                float away = 3 * Sin(1.5f);
                HalfEye(LeftEye);
                Dot(Lit, RightEye, EyeY, 10, 13);
                Dot(Screen, RightEye + away, EyeY - 7, 3, 3.5f);
                Dot(Screen, LeftEye + away, EyeY + 3, 2.5f, 2.5f);
                Arc(Lit, 2.5f, RightEye, 11, 10, 7, 215, 325);
                Lips(() => Curve(Lit, 3, 57, 53, 64, 50, 71, 49));
                break;
            case BongFace.Eat:
                Both(x =>
                {
                    Dot(Lit, x, EyeY + 2, 11, 13);
                    Dot(Screen, x, EyeY + 18, 15, 11);
                });
                float chew = 2 * Math.Abs(Sin(7));
                Curve(Lit, 3, 55, 46, 57, 50 + chew, 64, 51 + chew, 71, 50 + chew, 73, 46);
                Curve(Lit, 2.5f, 52, 47, 57, 44);
                Curve(Lit, 2.5f, 71, 44, 76, 47);
                Dot(Cake, 49, 55 + 1.5f * Sin(7), 1.5f, 1.5f);
                Dot(Cake, 80, 52 + 1.5f * Sin(7, 1), 1.5f, 1.5f);
                Dot(Cake, 84, 57 + 1.5f * Sin(7, 2), 1.5f, 1.5f);
                break;
            case BongFace.Tired:
                Sides((x, s) =>
                {
                    float y = EyeY + 4;
                    Curve(Lit, 2.5f, x - 12 * s, y, x + 11 * s, y - 5, x + 10 * s, y + 3, x + 3 * s, y + 8, x - 6 * s, y + 7, x - 12 * s, y);
                    Dot(Lit, x + 2 * s, y + 1, 3, 3.5f);
                });
                Lips(() => Pout(6, 5));
                Curve(Lit, 1.5f, 56, 3, 72, 3, 72, 11, 56, 11, 56, 3);
                Curve(Lit, 1.5f, 74.5f, 6, 74.5f, 8);
                if (_t % 1 < 0.6f) Curve(Low, 2.5f, 59, 6, 59, 8);
                break;
            default: Wait(14); break;
        }
    }

    private void Wait(float tall)
    {
        Both(x =>
        {
            // Chớp mắt chừng 4 giây một lần, khép rồi mở chứ không nhảy
            float beat = _t % 4, open = beat < 0.16f ? Math.Abs(beat - 0.08f) / 0.08f : 1;
            if (open < 0.25f) Curve(Lit, 3.5f, x - 11, EyeY, x + 11, EyeY);
            else RoundEye(x, EyeY, 11, tall * open);
        });
        Lips(() => Smile());
    }

    /// <summary>Hình bay quanh đầu: nốt nhạc, chữ z, dấu hỏi. Gốc tọa độ là góc trên bên phải đầu.</summary>
    private void Outside()
    {
        const float x0 = Middle + 74, y0 = -24;
        var ink = IsDark ? OnDark : Line;
        float bob = Sin(4);
        switch (Face)
        {
            case BongFace.Sing:
                Note(x0 - 5, y0 + 4 + bob);
                Note(x0 + 5, y0 + 12 - bob);
                break;
            case BongFace.Surprised:
                for (int i = 0; i < 2; i++)
                {
                    float x = x0 - 3 + 7 * i;
                    Curve(ink, 2.6f, x + 1, y0 - 5 + bob, x, y0 + 4 + bob);
                    Dot(ink, x - 0.5f, y0 + 9 + bob, 1.6f, 1.6f);
                }

                break;
            case BongFace.Sleepy:
                (float X, float Y, float R)[] zeds = [(-6, 11, 2), (-1, 4, 2.8f), (6, -4, 3.6f)];
                for (int i = 0; i < zeds.Length; i++)
                {
                    if (_t * 1.2f % 4 <= i) continue;
                    var (x, y, r) = (x0 + zeds[i].X, y0 + zeds[i].Y, zeds[i].R);
                    Curve(ink, 1.6f, x - r, y - r, x + r, y - r, x - r, y + r, x + r, y + r);
                }

                break;
            case BongFace.Think:
                Curve(ink, 2.2f, x0 - 4, y0 - 2 + bob, x0 - 2, y0 - 5 + bob, x0 + 2, y0 - 5 + bob, x0 + 4, y0 - 2 + bob, x0, y0 + 2 + bob, x0, y0 + 4 + bob);
                Dot(ink, x0, y0 + 8.5f + bob, 1.5f, 1.5f);
                break;
            case BongFace.Eat:
                Shape(Cake, x0 - 5, y0 + 3, x0 + 5, y0 + 3, x0 + 3, y0 + 10, x0 - 3, y0 + 10);
                Dot(ink, x0, y0 + 1 + bob / 2, 6.8f, 4.8f);
                Dot(Cake, x0, y0 + 1 + bob / 2, 5.8f, 3.8f);
                break;
            case BongFace.Furious:
                float puff = 1 + 0.25f * bob;
                foreach (float x in (float[])[x0, 2 * Middle - x0])
                {
                    foreach (var (dx, dy, r) in ((float, float, float)[])[(-3, 1, 3), (3, 1, 3), (0, -2, 3.5f)]) Dot(ink, x + dx * puff, y0 + dy * puff, r * puff, r * puff);
                    foreach (var (dx, dy, r) in ((float, float, float)[])[(-3, 1, 1.9f), (3, 1, 1.9f), (0, -2, 2.4f)]) Dot(White, x + dx * puff, y0 + dy * puff, r * puff, r * puff);
                }

                break;
        }

        void Note(float x, float y)
        {
            Dot(ink, x - 2, y + 4, 2.8f, 2.2f);
            Curve(ink, 1.6f, x, y + 4, x, y - 5, x + 4, y - 2);
        }
    }

    // ---------------------------------------------------------------- Từng bộ phận

    private static void Both(Action<float> eye)
    {
        eye(LeftEye);
        eye(RightEye);
    }

    /// <summary>Hai mắt đối xứng: 1 là bên trái, -1 là bên phải.</summary>
    private static void Sides(Action<float, int> eye)
    {
        eye(LeftEye, 1);
        eye(RightEye, -1);
    }

    /// <summary>Đang nói thì miệng mở theo tiếng, còn lại là miệng riêng của nét mặt.</summary>
    private void Lips(Action own)
    {
        if (Mouth is not { } open) own();
        else Hole(8 + 1.5f * (float)open, 1.4f + 7 * (float)open, 1);
    }

    private void Hole(float rx, float ry, float down)
    {
        _c.FillColor = Dim;
        Oval(Middle, MouthY + down, rx, ry);
        _c.StrokeColor = Lit;
        _c.StrokeSize = 2;
        _c.DrawEllipse(Middle - rx, MouthY + down - ry, rx * 2, ry * 2);
    }

    private void SmileEye(float x, float y = EyeY) => Arc(Lit, 4, x, y + 5, 12, 12, 200, 340);

    private void ShutEye(float x, float y = EyeY) => Arc(Lit, 3.5f, x, y - 4, 12, 10, 25, 155);

    private void RoundEye(float x, float y = EyeY, float rx = 10, float ry = 13)
    {
        Dot(Lit, x, y, rx, ry);
        if (ry > 9) Dot(Screen, x + 4, y - 5, 2.5f, 3.5f);
    }

    private void HalfEye(float x, float y = EyeY)
    {
        Dot(Lit, x, y, 11, 11);
        Shape(Screen, x - 14, y - 13, x + 14, y - 13, x + 14, y - 1, x - 14, y - 1);
        Curve(Lit, 3, x - 13, y - 1, x + 13, y - 1);
    }

    private void WideEye(float x, float y, float r, float pupil)
    {
        Dot(Lit, x, y, r, r);
        Dot(Screen, x, y, r * 0.55f, r * 0.55f);
        Dot(Lit, x, y, pupil, pupil);
    }

    private void FierceEye(float x, int s, float y)
    {
        Dot(Lit, x, y, 13, 12);
        Shape(Screen, x - 18 * s, y - 9, x + 18 * s, y + 5, x + 18 * s, y - 18, x - 18 * s, y - 18);
        Curve(Lit, 3, x - 7 * s, y - 13, x + 13 * s, y - 5);
    }

    private void Blush(bool lines = false)
    {
        foreach (float x in (float[])[LeftEye - 12, RightEye + 12])
        {
            Dot(Cheek, x, 40, 8, 4.5f);
            if (!lines) continue;
            for (int i = -4; i <= 4; i += 4) Curve(Lit, 1.5f, x + i - 1.5f, 42, x + i + 1.5f, 38);
        }
    }

    private void Drop(float x, float y, float r = 3)
    {
        var path = new PathF();
        path.MoveTo(x, y - 2.4f * r);
        path.QuadTo(x + r, y - r, x + r, y);
        path.CurveTo(x + r, y + 1.33f * r, x - r, y + 1.33f * r, x - r, y);
        path.QuadTo(x - r, y - r, x, y - 2.4f * r);
        path.Close();
        Fill(Tear, path);
    }

    private void Wave(float y, int wide)
    {
        var path = new PathF();
        for (int i = -wide; i <= wide; i++)
        {
            float py = y + 2 * (float)Math.Sin(i * 0.75 + _t * 6);
            if (i == -wide) path.MoveTo(Middle + i, py);
            else path.LineTo(Middle + i, py);
        }

        Draw(Lit, 3, path);
    }

    private void Smile(float rx = 8, float ry = 6) => Arc(Lit, 3, Middle, MouthY - 3, rx, ry, 20, 160);

    private void Pout(float rx = 8, float ry = 6) => Arc(Lit, 3, Middle, MouthY + 5, rx, ry, 205, 335);

    private void Grin(float rx = 11, float ry = 12)
    {
        var path = Curved(Middle, MouthY - 5, rx, ry, 0, 180);
        path.Close();
        Fill(Dim, path);
        Draw(Lit, 2, path);
    }

    private void Star(float x, float y, float r)
    {
        var path = new PathF();
        for (int i = 0; i < 8; i++)
        {
            double a = i * Math.PI / 4;
            float far = i % 2 == 0 ? r : r * 0.3f;
            float px = x + far * (float)Math.Sin(a) * (i % 4 == 0 ? 1 : 0.8f), py = y - far * (float)Math.Cos(a);
            if (i == 0) path.MoveTo(px, py);
            else path.LineTo(px, py);
        }

        path.Close();
        Fill(Lit, path);
    }

    private void Heart(float x, float y, float r)
    {
        var path = new PathF();
        for (int i = 0; i < 40; i++)
        {
            double g = i * Math.PI / 20;
            float px = x + r * (float)Math.Pow(Math.Sin(g), 3), py = y - r * (float)(13 * Math.Cos(g) - 5 * Math.Cos(2 * g) - 2 * Math.Cos(3 * g) - Math.Cos(4 * g)) / 16;
            if (i == 0) path.MoveTo(px, py);
            else path.LineTo(px, py);
        }

        path.Close();
        _c.FillPath(path);
    }

    // ---------------------------------------------------------------- Nét cơ bản

    private float Sin(float speed, float shift = 0) => (float)Math.Sin(_t * speed + shift);

    private void Dot(Color color, float x, float y, float rx, float ry)
    {
        _c.FillColor = color;
        Oval(x, y, rx, ry);
    }

    private void Oval(float x, float y, float rx, float ry) => _c.FillEllipse(x - rx, y - ry, rx * 2, ry * 2);

    private void Fill(Color color, PathF path)
    {
        _c.FillColor = color;
        _c.FillPath(path);
    }

    private void Draw(Color color, float size, PathF path)
    {
        _c.StrokeColor = color;
        _c.StrokeSize = size;
        _c.DrawPath(path);
    }

    private void Stroke(Color color, float size, float x1, float y1, float x2, float y2)
    {
        _c.StrokeColor = color;
        _c.StrokeSize = size;
        _c.DrawLine(x1, y1, x2, y2);
    }

    private void Shape(Color color, params ReadOnlySpan<float> points)
    {
        var path = Through(points);
        path.Close();
        Fill(color, path);
    }

    /// <summary>Nét liền đi qua các điểm, đầu và góc bo tròn.</summary>
    private void Curve(Color color, float size, params ReadOnlySpan<float> points) => Draw(color, size, Through(points));

    private static PathF Through(ReadOnlySpan<float> points)
    {
        var path = new PathF();
        path.MoveTo(points[0], points[1]);
        for (int i = 2; i + 1 < points.Length; i += 2) path.LineTo(points[i], points[i + 1]);
        return path;
    }

    private void Arc(Color color, float size, float x, float y, float rx, float ry, float from, float to) => Draw(color, size, Curved(x, y, rx, ry, from, to));

    private static PathF Curved(float x, float y, float rx, float ry, float from, float to)
    {
        var path = new PathF();
        for (int i = 0; i <= 20; i++)
        {
            double a = (from + (to - from) * i / 20) * Math.PI / 180;
            float px = x + rx * (float)Math.Cos(a), py = y + ry * (float)Math.Sin(a);
            if (i == 0) path.MoveTo(px, py);
            else path.LineTo(px, py);
        }

        return path;
    }

    // Hình bầu dục vuông vắn của đầu robot, tính một lần cho mỗi cỡ
    private static readonly Dictionary<(float, float, float, float), PathF> Pills = [];

    private static PathF Pill(float x, float y, float rx, float ry)
    {
        if (Pills.TryGetValue((x, y, rx, ry), out var known)) return known;
        const double power = 2 / 2.7;
        var path = new PathF();
        for (int i = 0; i < 120; i++)
        {
            double a = i * Math.PI / 60, c = Math.Cos(a), s = Math.Sin(a);
            float px = x + rx * (float)Math.CopySign(Math.Pow(Math.Abs(c), power), c), py = y + ry * (float)Math.CopySign(Math.Pow(Math.Abs(s), power), s);
            if (i == 0) path.MoveTo(px, py);
            else path.LineTo(px, py);
        }

        path.Close();
        return Pills[(x, y, rx, ry)] = path;
    }

    private static Color Blend(Color a, Color b, float t) => new(a.Red + (b.Red - a.Red) * t, a.Green + (b.Green - a.Green) * t, a.Blue + (b.Blue - a.Blue) * t);
}
