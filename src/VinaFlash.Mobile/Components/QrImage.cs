using QRCoder;

namespace VinaFlash.Mobile.Components;

/// <summary>Mã QR vẽ ngay trong app, luôn trên nền trắng để máy quét đọc được cả khi app ở chế độ tối.</summary>
public static class QrImage
{
    public static byte[] Png(string content, int pixelsPerModule = 12)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(content, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(pixelsPerModule);
    }

    public static View Card(string content, string description, double size = 240)
    {
        byte[] png = Png(content);
        var image = new Image
        {
            Source = ImageSource.FromStream(() => new MemoryStream(png)),
            WidthRequest = size,
            HeightRequest = size,
            HorizontalOptions = LayoutOptions.Center
        };
        SemanticProperties.SetDescription(image, description);
        return new Border
        {
            Content = image,
            BackgroundColor = Colors.White,
            StrokeThickness = 0,
            Padding = 8,
            HorizontalOptions = LayoutOptions.Center,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = DesignTokens.RadiusCard }
        };
    }
}
