namespace VinaFlash.Application.Services;

/// <summary>
/// Bề rộng dành cho chữ. Chữ được đo bằng điểm ảnh rồi đổi sang đơn vị của giao diện và đổi ngược lại khi vẽ;
/// hụt một phần điểm ảnh là máy coi như không vừa, đẩy chữ cái cuối xuống dòng và "bed" chỉ còn "be".
/// </summary>
public static class TextRoom
{
    /// <summary>Làm tròn lên rồi dư thêm một đơn vị, nhưng không vượt chỗ khung cha cho phép.</summary>
    public static double Widen(double measured, double available) =>
        measured <= 0 || double.IsNaN(measured) ? measured : Math.Min(Math.Max(measured, available), Math.Ceiling(measured) + 1);

    /// <summary>Cỡ chữ để từ dài nhất nằm trọn một dòng; không nhỏ hơn một nửa cỡ gốc.</summary>
    public static double Fit(double fontSize, double wordWidth, double available) =>
        wordWidth <= 0 || available <= 0 || wordWidth <= available ? fontSize : Math.Max(fontSize / 2, Math.Floor(fontSize * available / wordWidth * 2) / 2);
}
