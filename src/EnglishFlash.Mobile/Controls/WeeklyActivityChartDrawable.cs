using EnglishFlash.Application.DTOs;

namespace EnglishFlash.Mobile.Controls;

/// <summary>
/// Vẽ biểu đồ cột 7 ngày gần nhất bằng Microsoft.Maui.Graphics (IDrawable) - nhẹ, sắc nét, hỗ trợ Light/Dark mode.
/// </summary>
public sealed class WeeklyActivityChartDrawable : IDrawable
{
    public IReadOnlyList<DailyActivityDto> Data { get; set; } = Array.Empty<DailyActivityDto>();
    public bool IsDarkTheme { get; set; }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        canvas.SaveState();

        var gridColor = IsDarkTheme ? Color.FromArgb("#334155") : Color.FromArgb("#E2E8F0");
        var labelColor = IsDarkTheme ? Color.FromArgb("#94A3B8") : Color.FromArgb("#64748B");
        var barColor = IsDarkTheme ? Color.FromArgb("#818CF8") : Color.FromArgb("#4F46E5");
        var todayBarColor = IsDarkTheme ? Color.FromArgb("#34D399") : Color.FromArgb("#10B981");
        var emptyBarColor = IsDarkTheme ? Color.FromArgb("#1E293B") : Color.FromArgb("#F1F5F9");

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
        float barWidth = Math.Min(30f, slotWidth * 0.56f);

        for (int i = 0; i < Data.Count; i++)
        {
            var item = Data[i];
            bool isToday = i == Data.Count - 1;
            float centerX = horizontalPadding + slotWidth * i + slotWidth / 2f;
            float barX = centerX - barWidth / 2f;

            float ratio = (float)item.TotalReviews / maxVal;
            float barHeight = item.TotalReviews > 0 ? Math.Max(8f, ratio * chartHeight) : 4f;
            float barY = baseY - barHeight;

            // Vẽ cột bo góc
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
            canvas.FontColor = isToday ? (IsDarkTheme ? Colors.White : Color.FromArgb("#0F172A")) : labelColor;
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
