using System.Collections.Concurrent;
using VinaFlash.Application.Avatar;

namespace VinaFlash.Mobile.Components.Avatar;

/// <summary>
/// Tô nhân vật từ <see cref="AvatarArt"/>: cùng một bộ nét cho bong bóng 32dp trong danh sách lẫn hình lớn ở hồ sơ.
/// </summary>
public sealed class AvatarCanvasDrawable : IDrawable
{
    // Danh sách dài vẽ lại nhiều lần nên không đọc lại chuỗi nét mỗi lần tô
    private static readonly ConcurrentDictionary<string, PathF> Paths = new();

    private AvatarConfigDto _config = AvatarDefaults.For(string.Empty);
    private IReadOnlyList<AvatarShape>? _shapes;

    public AvatarConfigDto Config
    {
        get => _config;
        set
        {
            if (_config == value) return;
            (_config, _shapes) = (value, null);
        }
    }

    public void Draw(ICanvas canvas, RectF dirtyRect)
    {
        float size = MathF.Min(dirtyRect.Width, dirtyRect.Height);
        if (size <= 0) return;

        canvas.SaveState();
        canvas.Translate(dirtyRect.Center.X - size / 2, dirtyRect.Center.Y - size / 2);
        canvas.Scale(size / AvatarArt.Size, size / AvatarArt.Size);
        canvas.StrokeLineCap = LineCap.Round;
        canvas.StrokeLineJoin = LineJoin.Round;

        var shapes = _shapes ??= AvatarArt.Compose(_config);
        canvas.SaveState();
        canvas.ClipPath(Shape(AvatarArt.Disc));
        foreach (var shape in shapes.Where(s => !s.Over)) Paint(canvas, shape);
        canvas.RestoreState();
        foreach (var shape in shapes.Where(s => s.Over)) Paint(canvas, shape);
        canvas.RestoreState();
    }

    private static void Paint(ICanvas canvas, AvatarShape shape)
    {
        var path = Shape(shape.Path);
        if (shape.Fill is not null)
        {
            canvas.FillColor = Color.FromArgb(shape.Fill).WithAlpha(shape.Alpha);
            canvas.FillPath(path);
        }

        if (shape.Stroke is null) return;
        canvas.StrokeColor = Color.FromArgb(shape.Stroke).WithAlpha(shape.Alpha);
        canvas.StrokeSize = shape.Width;
        canvas.DrawPath(path);
    }

    private static PathF Shape(string data) => Paths.GetOrAdd(data, static d => PathBuilder.Build(d));
}
