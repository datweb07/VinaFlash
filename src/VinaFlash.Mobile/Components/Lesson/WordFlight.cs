using Microsoft.Maui.Controls.Shapes;

namespace VinaFlash.Mobile.Components;

/// <summary>Bóng của một từ bay từ kho lên câu (hoặc ngược lại), để mắt theo kịp từ vừa chạm.</summary>
public static class WordFlight
{
    /// <summary>Đọc chỗ đứng trước khi danh sách đổi, rồi bay tới chỗ mới khi đã xếp xong.</summary>
    public static async Task PlayAsync(Grid stage, VisualElement from, string word, Action move, Func<VisualElement?> landing)
    {
        if (Motion.Reduced)
        {
            move();
            return;
        }

        var start = Place(from, stage);
        double width = from.Width, height = from.Height;
        move();
        if (landing() is not { } to) return;
        to.Opacity = 0;
        // Đợi khung xếp chỗ cho từ mới
        await Task.Delay(32);
        var label = new Label { Text = word, FontFamily = "NunitoExtraBold", FontSize = DesignTokens.FontBody, HorizontalTextAlignment = TextAlignment.Center, VerticalTextAlignment = TextAlignment.Center, TextColor = ThemeTokenHelper.Themed("SecondaryText") };
        var ghost = new Border
        {
            Content = label, WidthRequest = width, HeightRequest = height, InputTransparent = true, ZIndex = 20,
            HorizontalOptions = LayoutOptions.Start, VerticalOptions = LayoutOptions.Start,
            BackgroundColor = ThemeTokenHelper.Themed("SecondarySoft"), Stroke = new SolidColorBrush(ThemeTokenHelper.Get("SecondaryLight")),
            StrokeThickness = DesignTokens.SizeBorder, StrokeShape = new RoundRectangle { CornerRadius = DesignTokens.RadiusSmall },
            TranslationX = start.X, TranslationY = start.Y
        };
        AutomationProperties.SetIsInAccessibleTree(ghost, false);
        Grid.SetRowSpan(ghost, Math.Max(1, stage.RowDefinitions.Count));
        stage.Add(ghost);
        try
        {
            await Motion.RunAsync(ghost, "flight", MotionTokens.Quick, t =>
            {
                // Chỗ đáp còn đang co giãn theo từ mới nên phải nhìn lại từng khung hình
                var end = Place(to, stage);
                ghost.TranslationX = start.X + (end.X - start.X) * t;
                ghost.TranslationY = start.Y + (end.Y - start.Y) * t - 14 * Math.Sin(t * Math.PI);
            }, Easing.CubicOut);
        }
        finally
        {
            stage.Remove(ghost);
            to.Opacity = 1;
        }
    }

    internal static Point Place(VisualElement view, VisualElement root)
    {
        double x = 0, y = 0;
        for (Element? at = view; at is VisualElement here && here != root; at = here.Parent)
        {
            x += here.X + here.TranslationX;
            y += here.Y + here.TranslationY;
            if (here.Parent is ScrollView scroll) y -= scroll.ScrollY;
        }

        return new Point(x, y);
    }
}
