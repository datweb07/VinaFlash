namespace VinaFlash.Mobile.Components.Speaking;

/// <summary>
/// Sóng âm 12 cột thuần Microsoft.Maui.Graphics (zero-allocation trong Draw, mượt 60fps, tôn trọng Reduce Motion).
/// </summary>
public sealed class WaveformDrawable : IDrawable
{
    private const int BarCount = 12;
    private readonly float[] _heights = new float[BarCount];
    private double _phase;

    public bool IsListening { get; set; }
    public bool ReduceMotion { get; set; }
    public double Amplitude { get; set; } = 0.15;

    public void Advance(double amplitude)
    {
        Amplitude = Math.Clamp(amplitude, 0.08, 1.0);
        _phase += 0.35;

        for (int i = 0; i < BarCount; i++)
        {
            if (ReduceMotion || !IsListening)
            {
                _heights[i] = 0.18f;
                continue;
            }

            // Tạo hình sóng cân đối ở giữa cao hơn hai bên
            float centerWeight = 1.0f - (MathF.Abs(i - (BarCount - 1) * 0.5f) / (BarCount * 0.6f));
            float wave = 0.5f + 0.5f * MathF.Sin((float)_phase + (i * 0.65f));
            float target = Math.Clamp((float)Amplitude * centerWeight * (0.45f + 0.55f * wave), 0.14f, 1.0f);
            _heights[i] = _heights[i] * 0.45f + target * 0.55f;
        }
    }

    public void Reset()
    {
        IsListening = false;
        Amplitude = 0.12;
        for (int i = 0; i < BarCount; i++)
        {
            _heights[i] = 0.16f;
        }
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        if (dirtyRect.Width <= 0 || dirtyRect.Height <= 0) return;

        float spacing = 6f;
        float barWidth = MathF.Min(8f, (dirtyRect.Width - (spacing * (BarCount - 1))) / BarCount);
        float totalWidth = (barWidth * BarCount) + (spacing * (BarCount - 1));
        float startX = (dirtyRect.Width - totalWidth) * 0.5f;
        float centerY = dirtyRect.Height * 0.5f;

        Color activeColor = IsListening
            ? ThemeTokenHelper.Get("SecondaryLight")
            : ThemeTokenHelper.Themed("TextMuted");

        canvas.FillColor = activeColor;

        for (int i = 0; i < BarCount; i++)
        {
            float h = MathF.Max(6f, (_heights[i] > 0 ? _heights[i] : 0.16f) * (dirtyRect.Height - 8f));
            float x = startX + i * (barWidth + spacing);
            float y = centerY - h * 0.5f;
            canvas.FillRoundedRectangle(x, y, barWidth, h, barWidth * 0.5f);
        }
    }
}
