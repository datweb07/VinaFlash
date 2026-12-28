using System.Numerics;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Cắt theo một hình vẽ ở hệ tọa độ riêng. Gọi trước Translate và Scale: trên Windows, ClipPath cắt thêm theo cỡ khung nhìn
/// nhưng tính bằng đơn vị đã co giãn, nên hình lớn thu nhỏ lại chỉ còn một góc.
/// </summary>
public static class ScaledClip
{
    public static void ClipTo(this ICanvas canvas, PathF path, float x, float y, float scale)
    {
        var placed = new PathF(path);
        placed.Transform(Matrix3x2.CreateScale(scale) * Matrix3x2.CreateTranslation(x, y));
        canvas.ClipPath(placed);
    }
}
