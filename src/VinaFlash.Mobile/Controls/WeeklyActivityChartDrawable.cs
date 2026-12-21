using VinaFlash.Application.DTOs;

namespace VinaFlash.Mobile.Controls;

/// <summary>
/// Vẽ biểu đồ cột 7 ngày gần nhất bằng Microsoft.Maui.Graphics (IDrawable) theo bộ Design Tokens VinaFlash.
/// </summary>
public sealed class WeeklyActivityChartDrawable : IDrawable
{
    public IReadOnlyList<DailyActivityDto> Data { get; set; } = Array.Empty<DailyActivityDto>();
    public bool IsDarkTheme { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();

        var gridColor = IsDarkTheme ? Color.FromArgb("#5F6368") : Color.FromArgb("#DADCE0");
        var labelColor = IsDarkTheme ? Color.FromArgb("#9AA0A6") : Color.FromArgb("#5F6368");
        var barColor = IsDarkTheme ? Color.FromArgb("#8AB4F8") : Color.FromArgb("#1A73E8");
        var todayBarColor = IsDarkTheme ? Color.FromArgb("#81C995") : Color.FromArgb("#1E8E3E");
        var emptyBarColor = IsDarkTheme ? Color.FromArgb("#3C4043") : Color.FromArgb("#F1F3F4");
        var todayTextColor = IsDarkTheme ? Color.FromArgb("#E8EAED") : Color.FromArgb("#202124");

        if (Data.Count == 0)
        {
            canvas.FontColor = labelColor;
            canvas.FontSize = 13;
            canvas.DrawString("Chưa có dữ liệu ôn tập", dirtyRect, HorizontalAlignment.Center, VerticalAlignment.Center);
            canvas.RestoreState();
            return;
        }

        const float topPadding = 24f;
        const float bottomPadding = 28f;
        const float horizontalPadding = 8f;

        float chartHeight = Math.Max(20f, dirtyRect.Height - topPadding - bottomPadding);
        float chartWidth = Math.Max(40f, dirtyRect.Width - horizontalPadding * 2);
        float baseY = topPadding + chartHeight;

        // Vẽ 3 đường lưới ngang mảnh
        canvas.StrokeColor = gridColor;
        canvas.StrokeSize = 1f;
        for (int i = 0; i <= 2; i++)
        {
            float y = topPadding + (chartHeight * i / 2f);
            canvas.DrawLine(horizontalPadding, y, horizontalPadding + chartWidth, y);
        }

        int maxVal = Math.Max(1, Data.Max(d => d.TotalReviews));
        float slotWidth = chartWidth / Data.Count;
        float barWidth = Math.Min(28f, slotWidth * 0.54f);

        for (int i = 0; i < Data.Count; i++)
        {
            var item = Data[i];
            bool isToday = i == Data.Count - 1;
            float centerX = horizontalPadding + slotWidth * i + slotWidth / 2f;
            float barX = centerX - barWidth / 2f;

            float ratio = (float)item.TotalReviews / maxVal;
            float barHeight = item.TotalReviews > 0 ? Math.Max(8f, ratio * chartHeight) : 4f;
            float barY = baseY - barHeight;

            // Vẽ cột bo góc phẳng
            canvas.FillColor = item.TotalReviews == 0
                ? emptyBarColor
                : (isToday ? todayBarColor : barColor);
            canvas.FillRoundedRectangle(barX, barY, barWidth, barHeight, 6f);

            // Số lượt ôn trên đỉnh cột
            if (item.TotalReviews > 0)
            {
                canvas.FontColor = isToday ? todayBarColor : labelColor;
                canvas.FontSize = 11;
                canvas.DrawString(
                    item.TotalReviews.ToString(),
                    centerX - 18f,
                    barY - 18f,
                    36f,
                    16f,
                    HorizontalAlignment.Center,
                    VerticalAlignment.Center);
            }

            // Nhãn ngày (dd/MM) dưới đáy
            canvas.FontColor = isToday ? todayTextColor : labelColor;
            canvas.FontSize = 11;
            canvas.DrawString(
                item.Date.ToString("dd/MM"),
                centerX - 24f,
                baseY + 6f,
                48f,
                18f,
                HorizontalAlignment.Center,
                VerticalAlignment.Center);
        }

        canvas.RestoreState();
    }
}
