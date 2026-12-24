namespace VinaFlash.Application.Effects;

public enum CardVerdict { None, Forgot, Remembered }

/// <summary>Luật kéo thẻ từ: thẻ nghiêng theo ngón tay, qua ngưỡng mới tính là đã trả lời.</summary>
public static class CardDrag
{
    public const double MaxAngle = 12;
    private const double Threshold = 0.28;

    public static double Angle(double dx, double width) =>
        width <= 0 ? 0 : Math.Clamp(dx / width * 24, -MaxAngle, MaxAngle);

    /// <summary>0 khi đứng yên, 1 khi vừa chạm ngưỡng: độ rõ của nhãn "Nhớ" / "Chưa nhớ".</summary>
    public static double Strength(double dx, double width) =>
        width <= 0 ? 0 : Math.Min(1, Math.Abs(dx) / (width * Threshold));

    public static CardVerdict Verdict(double dx, double width) =>
        Strength(dx, width) < 1 ? CardVerdict.None : dx > 0 ? CardVerdict.Remembered : CardVerdict.Forgot;
}
