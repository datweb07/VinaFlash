using VinaFlash.Application.Avatar;

namespace VinaFlash.Mobile.Components.Avatar;

/// <summary>
/// Bộ vẽ nhân vật Avatar ghép 7 lớp thuần Microsoft.Maui.Graphics (Client-side compositing).
/// 100% vector tự thiết kế cho VinaFlash: Nền -> Thân -> Mặt -> Tóc -> Mũ -> Phụ kiện -> Khung.
/// Sắc nét ở mọi kích thước (32dp đến 240dp), 0ms xem trước thời gian thực, 0KB asset ngoài.
/// </summary>
public sealed class AvatarCanvasDrawable : IDrawable
{
    public AvatarConfigDto Config { get; set; } = new(
        BackgroundCode: "bg_sky",
        BodyCode: "body_hoodie_green",
        FaceCode: "face_happy",
        HairCode: "hair_short_dark",
        HatCode: "hat_none",
        AccessoryCode: "acc_none",
        FrameCode: "frame_none");

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float size = MathF.Min(dirtyRect.Width, dirtyRect.Height);
        if (size <= 0) return;

        float cx = dirtyRect.Center.X;
        float cy = dirtyRect.Center.Y;
        float r = size * 0.45f;

        canvas.SaveState();

        // 1. LAYER BACKGROUND
        DrawBackground(canvas, cx, cy, r, Config.BackgroundCode);

        // 2. LAYER BODY
        DrawBody(canvas, cx, cy, r, Config.BodyCode);

        // 3. LAYER FACE
        DrawFace(canvas, cx, cy, r, Config.FaceCode);

        // 4. LAYER HAIR
        DrawHair(canvas, cx, cy, r, Config.HairCode);

        // 5. LAYER HAT
        DrawHat(canvas, cx, cy, r, Config.HatCode);

        // 6. LAYER ACCESSORY
        DrawAccessory(canvas, cx, cy, r, Config.AccessoryCode);

        // 7. LAYER FRAME
        DrawFrame(canvas, cx, cy, r, Config.FrameCode);

        canvas.RestoreState();
    }

    private static void DrawBackground(ICanvas canvas, float cx, float cy, float r, string code)
    {
        (Color bg, Color dot) = code switch
        {
            "bg_mint" => (Color.FromArgb("#D7FFB8"), Color.FromArgb("#91E957")),
            "bg_sunset" => (Color.FromArgb("#FFF3DB"), Color.FromArgb("#FFC800")),
            _ => (Color.FromArgb("#DDF4FF"), Color.FromArgb("#78D6FF"))
        };

        canvas.FillColor = bg;
        canvas.FillCircle(cx, cy, r);

        // Chấm sáng trang trí nhẹ
        canvas.FillColor = dot.WithAlpha(0.45f);
        canvas.FillCircle(cx - r * 0.55f, cy - r * 0.45f, r * 0.14f);
        canvas.FillCircle(cx + r * 0.58f, cy - r * 0.35f, r * 0.09f);
    }

    private static void DrawBody(ICanvas canvas, float cx, float cy, float r, string code)
    {
        (Color main, Color accent) = code switch
        {
            "body_polo_blue" => (Color.FromArgb("#1CB0F6"), Color.FromArgb("#1899D6")),
            "body_sweater_gold" => (Color.FromArgb("#FFC800"), Color.FromArgb("#E5B200")),
            _ => (Color.FromArgb("#58CC02"), Color.FromArgb("#58A700"))
        };

        // Vai & thân áo bo tròn gọn trong khung tròn
        float bodyW = r * 1.15f;
        float bodyH = r * 0.65f;
        float bodyX = cx - bodyW * 0.5f;
        float bodyY = cy + r * 0.28f;

        canvas.FillColor = main;
        canvas.FillRoundedRectangle(bodyX, bodyY, bodyW, bodyH, r * 0.32f);

        // Cổ áo / dây hoodie
        canvas.StrokeColor = accent;
        canvas.StrokeSize = MathF.Max(2f, r * 0.045f);
        canvas.DrawLine(cx - r * 0.14f, bodyY + r * 0.14f, cx - r * 0.14f, bodyY + r * 0.38f);
        canvas.DrawLine(cx + r * 0.14f, bodyY + r * 0.14f, cx + r * 0.14f, bodyY + r * 0.38f);
    }

    private static void DrawFace(ICanvas canvas, float cx, float cy, float r, string code)
    {
        Color skin = code == "face_focused"
            ? Color.FromArgb("#F5CBA7")
            : Color.FromArgb("#FFD8B1");

        float headR = r * 0.44f;
        float headCy = cy - r * 0.04f;

        // Cổ
        canvas.FillColor = skin;
        canvas.FillRoundedRectangle(cx - r * 0.12f, headCy + headR * 0.72f, r * 0.24f, r * 0.22f, 4f);

        // Tai hai bên
        canvas.FillCircle(cx - headR * 0.96f, headCy + headR * 0.05f, headR * 0.18f);
        canvas.FillCircle(cx + headR * 0.96f, headCy + headR * 0.05f, headR * 0.18f);

        // Khuôn mặt
        canvas.FillCircle(cx, headCy, headR);

        // Má hồng nhẹ
        canvas.FillColor = Color.FromArgb("#FF9A9E").WithAlpha(0.35f);
        canvas.FillCircle(cx - headR * 0.52f, headCy + headR * 0.2f, headR * 0.14f);
        canvas.FillCircle(cx + headR * 0.52f, headCy + headR * 0.2f, headR * 0.14f);

        // Mắt & miệng theo biểu cảm
        Color ink = Color.FromArgb("#2C3E50");
        canvas.FillColor = ink;
        canvas.StrokeColor = ink;
        canvas.StrokeSize = MathF.Max(2f, r * 0.045f);
        canvas.StrokeLineCap = LineCap.Round;

        float eyeY = headCy - headR * 0.06f;
        float eyeOffsetX = headR * 0.36f;
        float eyeR = headR * 0.1f;

        canvas.FillCircle(cx - eyeOffsetX, eyeY, eyeR);
        if (code == "face_wink")
        {
            canvas.DrawArc(cx + eyeOffsetX - eyeR * 1.2f, eyeY - eyeR * 0.6f, eyeR * 2.4f, eyeR * 1.4f, 0, 180, false, false);
        }
        else
        {
            canvas.FillCircle(cx + eyeOffsetX, eyeY, eyeR);
        }

        if (code == "face_focused")
        {
            // Lông mày tập trung + miệng mỉm nhẹ
            canvas.DrawLine(cx - eyeOffsetX - eyeR, eyeY - headR * 0.22f, cx - eyeOffsetX + eyeR, eyeY - headR * 0.17f);
            canvas.DrawLine(cx + eyeOffsetX - eyeR, eyeY - headR * 0.17f, cx + eyeOffsetX + eyeR, eyeY - headR * 0.22f);
            canvas.DrawLine(cx - headR * 0.2f, headCy + headR * 0.34f, cx + headR * 0.2f, headCy + headR * 0.34f);
        }
        else
        {
            // Nụ cười tươi
            canvas.DrawArc(cx - headR * 0.26f, headCy + headR * 0.14f, headR * 0.52f, headR * 0.36f, 200, 340, false, false);
        }
    }

    private static void DrawHair(ICanvas canvas, float cx, float cy, float r, string code)
    {
        Color hairColor = code switch
        {
            "hair_bob_brown" => Color.FromArgb("#6E473B"),
            "hair_spiky_indigo" => Color.FromArgb("#4B3F72"),
            _ => Color.FromArgb("#2C3E50")
        };

        float headR = r * 0.44f;
        float headCy = cy - r * 0.04f;
        canvas.FillColor = hairColor;

        // Phần mái trên trán
        canvas.FillEllipse(cx - headR * 0.98f, headCy - headR * 1.12f, headR * 1.96f, headR * 0.85f);

        if (code == "hair_bob_brown")
        {
            // Tóc bob ôm hai bên
            canvas.FillRoundedRectangle(cx - headR * 1.08f, headCy - headR * 0.5f, headR * 0.3f, headR * 1.15f, 8f);
            canvas.FillRoundedRectangle(cx + headR * 0.78f, headCy - headR * 0.5f, headR * 0.3f, headR * 1.15f, 8f);
        }
        else if (code == "hair_spiky_indigo")
        {
            // Chỏm tóc dựng cá tính
            var path = new PathF();
            path.MoveTo(cx - headR * 0.5f, headCy - headR * 0.8f);
            path.LineTo(cx - headR * 0.25f, headCy - headR * 1.38f);
            path.LineTo(cx, headCy - headR * 0.95f);
            path.LineTo(cx + headR * 0.28f, headCy - headR * 1.42f);
            path.LineTo(cx + headR * 0.55f, headCy - headR * 0.8f);
            path.Close();
            canvas.FillPath(path);
        }
    }

    private static void DrawHat(ICanvas canvas, float cx, float cy, float r, string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code == "hat_none") return;

        float headR = r * 0.44f;
        float topY = (cy - r * 0.04f) - headR * 0.78f;

        if (code == "hat_conical_vn")
        {
            // Nón Lá VinaFlash truyền thống (chóp tam giác mềm màu vàng rơm + vành nhấn)
            var cone = new PathF();
            cone.MoveTo(cx, topY - headR * 0.92f);
            cone.LineTo(cx - headR * 1.35f, topY + headR * 0.12f);
            cone.LineTo(cx + headR * 1.35f, topY + headR * 0.12f);
            cone.Close();

            canvas.FillColor = Color.FromArgb("#F4D03F");
            canvas.FillPath(cone);

            canvas.StrokeColor = Color.FromArgb("#D4AC0D");
            canvas.StrokeSize = MathF.Max(2f, r * 0.035f);
            canvas.DrawPath(cone);

            // Quai nón màu đỏ nhẹ
            canvas.StrokeColor = Color.FromArgb("#FF4B4B").WithAlpha(0.75f);
            canvas.DrawLine(cx - headR * 0.55f, topY + headR * 0.12f, cx, topY + headR * 1.32f);
            canvas.DrawLine(cx + headR * 0.55f, topY + headR * 0.12f, cx, topY + headR * 1.32f);
        }
        else if (code == "hat_santa")
        {
            var cap = new PathF();
            cap.MoveTo(cx - headR * 0.95f, topY + headR * 0.1f);
            cap.QuadTo(cx - headR * 0.3f, topY - headR * 1.25f, cx + headR * 1.15f, topY - headR * 0.35f);
            cap.LineTo(cx + headR * 0.95f, topY + headR * 0.1f);
            cap.Close();
            canvas.FillColor = Color.FromArgb("#E5393F");
            canvas.FillPath(cap);
            canvas.FillColor = Colors.White;
            canvas.FillRoundedRectangle(cx - headR * 1.08f, topY - headR * 0.04f, headR * 2.16f, headR * 0.34f, headR * 0.17f);
            canvas.FillCircle(cx + headR * 1.15f, topY - headR * 0.3f, headR * 0.22f);
        }
        else if (code == "hat_khan_dong")
        {
            // Khăn đóng: các nếp vải xếp chồng, viền vàng
            canvas.FillColor = Color.FromArgb("#B91C1C");
            canvas.FillRoundedRectangle(cx - headR * 1.08f, topY - headR * 0.5f, headR * 2.16f, headR * 0.72f, headR * 0.36f);
            canvas.StrokeColor = Color.FromArgb("#FFC800");
            canvas.StrokeSize = MathF.Max(2f, r * 0.03f);
            canvas.DrawLine(cx - headR * 0.95f, topY - headR * 0.26f, cx, topY - headR * 0.04f);
            canvas.DrawLine(cx, topY - headR * 0.04f, cx + headR * 0.95f, topY - headR * 0.26f);
        }
        else if (code == "hat_cap_blue")
        {
            canvas.FillColor = Color.FromArgb("#1CB0F6");
            canvas.FillRoundedRectangle(cx - headR * 0.95f, topY - headR * 0.42f, headR * 1.9f, headR * 0.55f, headR * 0.28f);
            canvas.FillColor = Color.FromArgb("#1899D6");
            canvas.FillRoundedRectangle(cx - headR * 0.3f, topY - headR * 0.02f, headR * 1.55f, headR * 0.18f, 6f);
        }
    }

    private static void DrawAccessory(ICanvas canvas, float cx, float cy, float r, string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code == "acc_none") return;

        float headR = r * 0.44f;
        float headCy = cy - r * 0.04f;

        if (code == "acc_glasses_round")
        {
            float eyeY = headCy - headR * 0.06f;
            float offset = headR * 0.36f;
            float lensR = headR * 0.23f;

            canvas.StrokeColor = Color.FromArgb("#2C3E50");
            canvas.StrokeSize = MathF.Max(2f, r * 0.04f);
            canvas.DrawCircle(cx - offset, eyeY, lensR);
            canvas.DrawCircle(cx + offset, eyeY, lensR);
            canvas.DrawLine(cx - offset + lensR, eyeY, cx + offset - lensR, eyeY);
        }
        else if (code == "acc_headphones")
        {
            canvas.StrokeColor = Color.FromArgb("#CE82FF");
            canvas.StrokeSize = MathF.Max(3f, r * 0.065f);
            canvas.DrawArc(cx - headR * 1.05f, headCy - headR * 1.12f, headR * 2.1f, headR * 2.0f, 0, 180, false, false);

            canvas.FillColor = Color.FromArgb("#A355DB");
            canvas.FillRoundedRectangle(cx - headR * 1.22f, headCy - headR * 0.22f, headR * 0.28f, headR * 0.56f, 8f);
            canvas.FillRoundedRectangle(cx + headR * 0.94f, headCy - headR * 0.22f, headR * 0.28f, headR * 0.56f, 8f);
        }
    }

    private static void DrawFrame(ICanvas canvas, float cx, float cy, float r, string? code)
    {
        if (string.IsNullOrWhiteSpace(code) || code == "frame_none")
        {
            canvas.StrokeColor = Color.FromArgb("#E5E5E5");
            canvas.StrokeSize = MathF.Max(2f, r * 0.04f);
            canvas.DrawCircle(cx, cy, r);
            return;
        }

        Color ringColor = code == "frame_golden_lotus"
            ? Color.FromArgb("#FFC800")
            : Color.FromArgb("#58CC02");

        Color outerGlow = code == "frame_golden_lotus"
            ? Color.FromArgb("#FF9600")
            : Color.FromArgb("#58A700");

        canvas.StrokeColor = outerGlow;
        canvas.StrokeSize = MathF.Max(4f, r * 0.095f);
        canvas.DrawCircle(cx, cy, r);

        canvas.StrokeColor = ringColor;
        canvas.StrokeSize = MathF.Max(2.5f, r * 0.055f);
        canvas.DrawCircle(cx, cy, r * 0.96f);

        // Ngôi sao nhỏ đính trên đỉnh khung
        canvas.FillColor = ringColor;
        canvas.FillCircle(cx, cy - r, r * 0.11f);
    }
}
