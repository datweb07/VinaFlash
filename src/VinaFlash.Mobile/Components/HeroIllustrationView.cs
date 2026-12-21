namespace VinaFlash.Mobile.Components;

public enum HeroIllustrationKind
{
    Flashy,
    Flashcards,
    Trophy
}

/// <summary>
/// Minh họa vector chuẩn bảng màu VinaFlash (Flashy linh vật xanh lam quàng khăn đỏ, Bộ thẻ Flashcard, Cúp thành tích).
/// </summary>
public sealed class HeroIllustrationView : GraphicsView
{
    public static readonly BindableProperty KindProperty = BindableProperty.Create(
        nameof(Kind), typeof(HeroIllustrationKind), typeof(HeroIllustrationView), HeroIllustrationKind.Flashy,
        propertyChanged: (b, _, _) => ((HeroIllustrationView)b).SyncDrawable());

    private readonly HeroIllustrationDrawable _drawable = new();

    public HeroIllustrationKind Kind
    {
        get => (HeroIllustrationKind)GetValue(KindProperty);
        set => SetValue(KindProperty, value);
    }

    public HeroIllustrationView()
    {
        Drawable = _drawable;
        SyncDrawable();
    }

    private void SyncDrawable()
    {
        _drawable.Kind = Kind;
        Invalidate();
    }

    private sealed class HeroIllustrationDrawable : IDrawable
    {
        public HeroIllustrationKind Kind { get; set; } = HeroIllustrationKind.Flashy;

        public void Draw(ICanvas canvas, RectF dirtyRect)
        {
            canvas.SaveState();
            float s = Math.Min(dirtyRect.Width, dirtyRect.Height);
            float ox = (dirtyRect.Width - s) / 2f;
            float oy = (dirtyRect.Height - s) / 2f;
            canvas.Translate(ox, oy);

            switch (Kind)
            {
                case HeroIllustrationKind.Flashcards:
                    DrawFlashcards(canvas, s);
                    break;
                case HeroIllustrationKind.Trophy:
                    DrawTrophy(canvas, s);
                    break;
                default:
                    DrawFlashy(canvas, s);
                    break;
            }

            canvas.RestoreState();
        }

        private static void DrawFlashy(ICanvas canvas, float s)
        {
            // Đuôi khăn đỏ bay bên trái (#DD3445, #FF494B, #FFDA48)
            canvas.FillColor = Color.FromArgb("#DD3445");
            canvas.FillRoundedRectangle(s * 0.10f, s * 0.49f, s * 0.24f, s * 0.11f, s * 0.05f);
            canvas.FillColor = Color.FromArgb("#FF494B");
            canvas.FillRoundedRectangle(s * 0.12f, s * 0.56f, s * 0.22f, s * 0.10f, s * 0.05f);
            canvas.FillColor = Color.FromArgb("#FFDA48");
            canvas.FillRoundedRectangle(s * 0.18f, s * 0.58f, s * 0.09f, s * 0.06f, s * 0.03f);

            // Chân cam (#FF9633)
            canvas.FillColor = Color.FromArgb("#FF9633");
            canvas.FillEllipse(s * 0.32f, s * 0.77f, s * 0.14f, s * 0.11f);
            canvas.FillEllipse(s * 0.55f, s * 0.77f, s * 0.14f, s * 0.11f);

            // Cánh vẫy bên phải (#099AEB / #057CD1)
            canvas.SaveState();
            canvas.Rotate(-22, s * 0.75f, s * 0.42f);
            canvas.FillColor = Color.FromArgb("#099AEB");
            canvas.FillEllipse(s * 0.65f, s * 0.28f, s * 0.24f, s * 0.16f);
            canvas.RestoreState();

            // Cánh dưới bên trái (#0A93E6)
            canvas.SaveState();
            canvas.Rotate(18, s * 0.24f, s * 0.62f);
            canvas.FillColor = Color.FromArgb("#0A93E6");
            canvas.FillEllipse(s * 0.13f, s * 0.53f, s * 0.22f, s * 0.14f);
            canvas.RestoreState();

            // Thân chim Flashy (#129FF3)
            canvas.FillColor = Color.FromArgb("#129FF3");
            canvas.FillEllipse(s * 0.22f, s * 0.11f, s * 0.56f, s * 0.72f);

            // Chỏm lông nhỏ trên đỉnh đầu
            canvas.FillEllipse(s * 0.45f, s * 0.05f, s * 0.11f, s * 0.12f);

            // Ánh sáng trên đầu (#54C4FF)
            canvas.FillColor = Color.FromArgb("#54C4FF");
            canvas.FillEllipse(s * 0.31f, s * 0.21f, s * 0.11f, s * 0.09f);

            // Bụng trắng kem (#FFFDF6)
            canvas.FillColor = Color.FromArgb("#FFFDF6");
            canvas.FillEllipse(s * 0.34f, s * 0.54f, s * 0.34f, s * 0.26f);

            // Khăn quàng cổ (#FF494B + sọc #FFDA48)
            canvas.FillColor = Color.FromArgb("#FF494B");
            canvas.FillRoundedRectangle(s * 0.23f, s * 0.48f, s * 0.54f, s * 0.12f, s * 0.06f);
            canvas.FillColor = Color.FromArgb("#FFDA48");
            canvas.FillRoundedRectangle(s * 0.37f, s * 0.52f, s * 0.10f, s * 0.05f, s * 0.025f);

            // Má hồng (#FF8B86)
            canvas.FillColor = Color.FromArgb("#FF8B86");
            canvas.FillEllipse(s * 0.33f, s * 0.39f, s * 0.09f, s * 0.055f);
            canvas.FillEllipse(s * 0.61f, s * 0.37f, s * 0.09f, s * 0.055f);

            // Đôi mắt (#142F51 + ánh trắng #FFFFFF)
            canvas.FillColor = Color.FromArgb("#142F51");
            canvas.FillEllipse(s * 0.41f, s * 0.30f, s * 0.065f, s * 0.085f);
            canvas.FillEllipse(s * 0.59f, s * 0.29f, s * 0.065f, s * 0.085f);
            canvas.FillColor = Colors.White;
            canvas.FillCircle(s * 0.435f, s * 0.33f, s * 0.018f);
            canvas.FillCircle(s * 0.615f, s * 0.32f, s * 0.018f);

            // Mỏ cười (#FFD34B / #FFAF27 / #FF7962)
            canvas.FillColor = Color.FromArgb("#FFAF27");
            canvas.FillEllipse(s * 0.48f, s * 0.37f, s * 0.14f, s * 0.10f);
            canvas.FillColor = Color.FromArgb("#FFD34B");
            canvas.FillEllipse(s * 0.48f, s * 0.35f, s * 0.14f, s * 0.065f);

            // Ngôi sao lấp lánh (#FFCE39)
            DrawSparkle(canvas, s * 0.16f, s * 0.30f, s * 0.06f, Color.FromArgb("#FFCE39"));
            DrawSparkle(canvas, s * 0.86f, s * 0.65f, s * 0.05f, Color.FromArgb("#FFCE39"));
        }

        private static void DrawFlashcards(ICanvas canvas, float s)
        {
            // Thẻ phía sau (nghiêng trái, xanh lam #1CB0F6 / viền #1899D6)
            canvas.SaveState();
            canvas.Rotate(-14, s * 0.42f, s * 0.52f);
            canvas.FillColor = Color.FromArgb("#1CB0F6");
            canvas.FillRoundedRectangle(s * 0.18f, s * 0.22f, s * 0.44f, s * 0.56f, s * 0.09f);
            canvas.StrokeColor = Color.FromArgb("#1899D6");
            canvas.StrokeSize = s * 0.025f;
            canvas.DrawRoundedRectangle(s * 0.18f, s * 0.22f, s * 0.44f, s * 0.56f, s * 0.09f);
            canvas.RestoreState();

            // Thẻ phía trước (nghiêng phải, nền trắng viền #1CB0F6)
            canvas.SaveState();
            canvas.Rotate(10, s * 0.58f, s * 0.50f);
            canvas.FillColor = Colors.White;
            canvas.FillRoundedRectangle(s * 0.36f, s * 0.20f, s * 0.46f, s * 0.58f, s * 0.09f);
            canvas.StrokeColor = Color.FromArgb("#1CB0F6");
            canvas.StrokeSize = s * 0.028f;
            canvas.DrawRoundedRectangle(s * 0.36f, s * 0.20f, s * 0.46f, s * 0.58f, s * 0.09f);

            // Quả táo đỏ trên thẻ (#FF4B4B + lá xanh #58CC02)
            canvas.FillColor = Color.FromArgb("#FF4B4B");
            canvas.FillCircle(s * 0.59f, s * 0.50f, s * 0.13f);
            canvas.FillColor = Color.FromArgb("#58CC02");
            canvas.FillEllipse(s * 0.60f, s * 0.32f, s * 0.08f, s * 0.045f);
            canvas.FillColor = Color.FromArgb("#142F51");
            canvas.FillCircle(s * 0.55f, s * 0.49f, s * 0.018f);
            canvas.FillCircle(s * 0.63f, s * 0.49f, s * 0.018f);
            canvas.RestoreState();

            // Lấp lánh (#FFC800 & #1CB0F6)
            DrawSparkle(canvas, s * 0.14f, s * 0.64f, s * 0.055f, Color.FromArgb("#FFC800"));
            DrawSparkle(canvas, s * 0.87f, s * 0.44f, s * 0.055f, Color.FromArgb("#FFC800"));
            DrawSparkle(canvas, s * 0.54f, s * 0.10f, s * 0.045f, Color.FromArgb("#1CB0F6"));
        }

        private static void DrawTrophy(ICanvas canvas, float s)
        {
            // Quai cúp hai bên (#E5B200)
            canvas.StrokeColor = Color.FromArgb("#E5B200");
            canvas.StrokeSize = s * 0.055f;
            canvas.DrawEllipse(s * 0.15f, s * 0.26f, s * 0.18f, s * 0.24f);
            canvas.DrawEllipse(s * 0.67f, s * 0.26f, s * 0.18f, s * 0.24f);

            // Thân cúp vàng (#FFC800)
            canvas.FillColor = Color.FromArgb("#FFC800");
            canvas.FillRoundedRectangle(s * 0.27f, s * 0.18f, s * 0.46f, s * 0.42f, s * 0.16f);

            // Viền miệng cúp sáng (#FFE066)
            canvas.FillColor = Color.FromArgb("#FFE066");
            canvas.FillRoundedRectangle(s * 0.24f, s * 0.16f, s * 0.52f, s * 0.09f, s * 0.045f);

            // Cổ cúp & đế cúp (#E5B200 & #FF9600)
            canvas.FillColor = Color.FromArgb("#E5B200");
            canvas.FillRectangle(s * 0.44f, s * 0.58f, s * 0.12f, s * 0.14f);
            canvas.FillRoundedRectangle(s * 0.31f, s * 0.70f, s * 0.38f, s * 0.10f, s * 0.04f);
            canvas.FillColor = Color.FromArgb("#FF9600");
            canvas.FillRoundedRectangle(s * 0.25f, s * 0.78f, s * 0.50f, s * 0.09f, s * 0.045f);

            // Ngôi sao sáng giữa cúp
            DrawSparkle(canvas, s * 0.50f, s * 0.39f, s * 0.08f, Colors.White);

            // Confetti & sparkles
            DrawSparkle(canvas, s * 0.14f, s * 0.18f, s * 0.055f, Color.FromArgb("#CE82FF"));
            DrawSparkle(canvas, s * 0.87f, s * 0.20f, s * 0.055f, Color.FromArgb("#1CB0F6"));
            DrawSparkle(canvas, s * 0.84f, s * 0.64f, s * 0.05f, Color.FromArgb("#FF4B4B"));
            DrawSparkle(canvas, s * 0.16f, s * 0.66f, s * 0.05f, Color.FromArgb("#58CC02"));
        }

        private static void DrawSparkle(ICanvas canvas, float cx, float cy, float r, Color color)
        {
            var p = new PathF();
            p.MoveTo(cx, cy - r);
            p.QuadTo(cx, cy, cx + r, cy);
            p.QuadTo(cx, cy, cx, cy + r);
            p.QuadTo(cx, cy, cx - r, cy);
            p.QuadTo(cx, cy, cx, cy - r);
            p.Close();

            canvas.FillColor = color;
            canvas.FillPath(p);
        }
    }
}
