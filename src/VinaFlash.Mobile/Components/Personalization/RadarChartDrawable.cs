using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Personalization;

namespace VinaFlash.Mobile.Components.Personalization;

/// <summary>
/// Biểu đồ Radar 5 kỹ năng (Nghe / Nói / Đọc / Viết / Từ vựng) vẽ thuần Microsoft.Maui.Graphics (0 package ngoài).
/// Hỗ trợ Light/Dark và sắc nét ở mọi độ phân giải.
/// </summary>
public sealed class RadarChartDrawable : IDrawable
{
    public RadarSkillScoresDto Scores { get; set; } = new(
        30, 30, 30, 30, 30, 30,
        Domain.Enums.CefrLevel.A1,
        AppStrings.A1SoCap,
        ProficiencyAndAdaptiveEngine.ProficiencyDisclaimerVi);

    public bool IsDarkTheme { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float size = MathF.Min(dirtyRect.Width, dirtyRect.Height);
        if (size <= 40) return;

        float cx = dirtyRect.Center.X;
        float cy = dirtyRect.Center.Y;
        float maxRadius = size * 0.34f;

        var labels = new[]
        {
            $"Nghe\n{Scores.Listening}",
            string.Format(AppStrings.NoiFormat, Scores.Speaking),
            string.Format(AppStrings.DocFormat, Scores.Reading),
            string.Format(AppStrings.VietFormat, Scores.Writing),
            string.Format(AppStrings.TuVungFormat, Scores.Vocabulary)
        };

        var values = new[]
        {
            Math.Clamp(Scores.Listening, 0, 100) / 100f,
            Math.Clamp(Scores.Speaking, 0, 100) / 100f,
            Math.Clamp(Scores.Reading, 0, 100) / 100f,
            Math.Clamp(Scores.Writing, 0, 100) / 100f,
            Math.Clamp(Scores.Vocabulary, 0, 100) / 100f
        };

        canvas.SaveState();

        var gridColor = IsDarkTheme ? Color.FromArgb("#37464F") : Color.FromArgb("#D9E2EC");
        var labelColor = IsDarkTheme ? Color.FromArgb("#F1F5F9") : Color.FromArgb("#1E293B");
        var fillColor = Color.FromArgb("#4D1CB0F6");
        var strokeColor = Color.FromArgb("#1CB0F6");
        var dotColor = Color.FromArgb("#58CC02");

        // 1. Vẽ 4 lưới ngũ giác đồng tâm (25%, 50%, 75%, 100%)
        canvas.StrokeColor = gridColor;
        canvas.StrokeSize = 1.2f;
        for (int ring = 1; ring <= 4; ring++)
        {
            float r = maxRadius * (ring / 4f);
            var ringPath = BuildPolygonPath(cx, cy, [r, r, r, r, r]);
            canvas.DrawPath(ringPath);
        }

        // 2. Vẽ 5 trục từ tâm ra 5 đỉnh
        for (int i = 0; i < 5; i++)
        {
            var pt = GetVertex(cx, cy, maxRadius, i);
            canvas.DrawLine(cx, cy, pt.X, pt.Y);
        }

        // 3. Vẽ đa giác điểm số 5 kỹ năng
        var radii = values.Select(v => MathF.Max(maxRadius * 0.12f, maxRadius * v)).ToArray();
        var dataPath = BuildPolygonPath(cx, cy, radii);

        canvas.FillColor = fillColor;
        canvas.FillPath(dataPath);

        canvas.StrokeColor = strokeColor;
        canvas.StrokeSize = 2.5f;
        canvas.DrawPath(dataPath);

        // 4. Vẽ điểm đỉnh và nhãn tiếng Việt
        canvas.FontColor = labelColor;
        canvas.FontSize = 12f;

        for (int i = 0; i < 5; i++)
        {
            var dataPt = GetVertex(cx, cy, radii[i], i);
            canvas.FillColor = dotColor;
            canvas.FillCircle(dataPt.X, dataPt.Y, 4.5f);

            var labelPt = GetVertex(cx, cy, maxRadius + 28f, i);
            var box = new RectF(labelPt.X - 36, labelPt.Y - 16, 72, 32);
            canvas.DrawString(labels[i], box, HorizontalAlignment.Center, VerticalAlignment.Center);
        }

        canvas.RestoreState();
    }

    private static PathF BuildPolygonPath(float cx, float cy, float[] radii)
    {
        var path = new PathF();
        for (int i = 0; i < 5; i++)
        {
            var p = GetVertex(cx, cy, radii[i], i);
            if (i == 0) path.MoveTo(p);
            else path.LineTo(p);
        }
        path.Close();
        return path;
    }

    private static PointF GetVertex(float cx, float cy, float radius, int index)
    {
        // Đỉnh 0 hướng thẳng lên trên (-90 độ)
        double angleRad = (-90.0 + index * 72.0) * Math.PI / 180.0;
        return new PointF(
            cx + radius * (float)Math.Cos(angleRad),
            cy + radius * (float)Math.Sin(angleRad));
    }
}
