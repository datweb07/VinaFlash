using SkiaSharp;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components.Rewards;

/// <summary>Ảnh chia sẻ mốc chuỗi ngày: chỉ có tên hiển thị và số ngày, không có email hay mã mời.</summary>
public static class StreakShareCard
{
    private const int Width = 1080, Height = 1350;

    public static async Task ShareAsync(int days)
    {
        try
        {
            string path = await RenderAsync(days);
            await Share.Default.RequestAsync(new ShareFileRequest { Title = string.Format(AppStrings.ChuoiNgayFormat, days), File = new ShareFile(path) });
        }
        catch (Exception ex)
        {
            // Người dùng hủy chia sẻ hoặc nền tảng không hỗ trợ
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
    }

    public static async Task<string> RenderAsync(int days)
    {
        var user = await IPlatformApplication.Current!.Services.GetRequiredService<ITokenStorageService>().GetCachedUserAsync();
        using var bold = await FontAsync();
        using var flashy = await VfLottieView.LoadAnimationAsync("flashy", StreakOutfit.For(days));
        using var flame = await VfLottieView.LoadAnimationAsync("flame");

        using var surface = SKSurface.Create(new SKImageInfo(Width, Height));
        var canvas = surface.Canvas;
        using (var sky = new SKPaint())
        {
            sky.Shader = SKShader.CreateLinearGradient(new(0, 0), new(0, Height), [Skia("CelebrationScrimColor"), Skia("WarningTextLight")], SKShaderTileMode.Clamp);
            canvas.DrawRect(0, 0, Width, Height, sky);
        }

        flame.SeekFrame(flame.OutPoint > 92 ? 92 : 0); // đầu đoạn cháy đều
        flame.Render(canvas, new SKRect(90, 60, 990, 960));
        flashy.SeekFrame(0);
        flashy.Render(canvas, new SKRect(270, 330, 810, 870));

        Write(days.ToString(), 200, 1060, "GoldLight");
        Write(AppStrings.ChuoiNgayHocTiengAnh, 52, 1140, "OnColor");
        if (!string.IsNullOrWhiteSpace(user?.DisplayName)) Write(user.DisplayName, 46, 1222, "OnColor");
        Write("VinaFlash", 38, 1304, "GoldLight");

        string path = Path.Combine(FileSystem.CacheDirectory, $"vinaflash_streak_{days}.png");
        using var image = surface.Snapshot();
        using var png = image.Encode(SKEncodedImageFormat.Png, 95);
        await using var file = File.Create(path);
        png.SaveTo(file);
        return path;

        void Write(string text, float size, float y, string color)
        {
            using var font = new SKFont(bold, size);
            float width = font.MeasureText(text);
            if (width > Width - 120) font.Size = size * (Width - 120) / width;
            using var paint = new SKPaint { Color = Skia(color), IsAntialias = true };
            canvas.DrawText(text, Width / 2f, y, SKTextAlign.Center, font, paint);
        }
    }

    private static SKColor Skia(string key)
    {
        var c = ThemeTokenHelper.Get(key);
        return new SKColor((byte)(c.Red * 255), (byte)(c.Green * 255), (byte)(c.Blue * 255));
    }

    private static async Task<SKTypeface> FontAsync()
    {
        try
        {
            await using var stream = await FileSystem.OpenAppPackageFileAsync("Nunito-ExtraBold.ttf");
            using var copy = new MemoryStream();
            await stream.CopyToAsync(copy);
            copy.Position = 0;
            if (SKTypeface.FromStream(copy) is { } nunito) return nunito;
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }

        return SKTypeface.FromFamilyName(null, SKFontStyle.Bold);
    }
}
