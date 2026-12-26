using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Ngôi sao bốn cánh lóe lên ở góc một vật rồi tắt. Chỉ để trang trí, tự dọn sau khi xong.</summary>
public static class Twinkle
{
    private const string Star = "M12,0 C13,8 16,11 24,12 C16,13 13,16 12,24 C11,16 8,13 0,12 C8,11 11,8 12,0 Z";

    /// <param name="X">0 là mép trái, 1 là mép phải của vật.</param>
    /// <param name="Y">0 là mép trên, 1 là mép dưới.</param>
    /// <param name="Size">Bề ngang ngôi sao.</param>
    /// <param name="Delay">Lóe muộn hơn bao nhiêu (ms).</param>
    public readonly record struct Spot(double X, double Y, double Size = 16, double Delay = 0);

    /// <summary>Hai góc chéo nhau, dùng cho thẻ và ô số.</summary>
    public static readonly Spot[] Corners = [new(0.04, 0.02, 20), new(0.96, 0.9, 16, 120), new(0.9, 0.04, 12, 200)];

    public static async Task PlayAsync(Grid host, params Spot[] spots)
    {
        if (Motion.Reduced || !host.IsLoaded) return;
        await Task.WhenAll(spots.Select(spot => ShineAsync(host, spot)));
    }

    private static async Task ShineAsync(Grid host, Spot spot)
    {
        var star = VfGlyphs.Draw(Star, spot.Size, ThemeTokenHelper.Get("GoldLight"));
        star.HorizontalOptions = star.VerticalOptions = LayoutOptions.Start;
        star.TranslationX = host.Width * spot.X - spot.Size / 2;
        star.TranslationY = host.Height * spot.Y - spot.Size / 2;
        star.Scale = 0;
        AutomationProperties.SetIsInAccessibleTree(star, false);
        Grid.SetRowSpan(star, Math.Max(1, host.RowDefinitions.Count));
        Grid.SetColumnSpan(star, Math.Max(1, host.ColumnDefinitions.Count));
        host.Add(star);
        try
        {
            await Motion.ShownAsync(star);
            await Motion.Delay(spot.Delay);
            await Motion.RunAsync(star, "twinkle", MotionTokens.Emphasis, t =>
            {
                star.Scale = Motion.Keys(t, (0, 0), (0.4, 1), (0.6, 0.9), (1, 0));
                star.Rotation = 70 * t;
            }, Easing.Linear);
        }
        finally
        {
            host.Remove(star);
        }
    }
}
