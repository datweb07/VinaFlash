namespace VinaFlash.Application.Services;

/// <summary>Câu đếm ngược dùng chung cho nhiệm vụ, giải đấu và sự kiện.</summary>
public static class CountdownText
{
    public const string Ended = "Đã kết thúc";

    public static string Format(TimeSpan remaining)
    {
        if (remaining <= TimeSpan.Zero) return Ended;
        if (remaining.TotalDays >= 1) return $"Còn {(int)remaining.TotalDays} ngày";
        if (remaining.TotalHours >= 1) return $"Còn {(int)remaining.TotalHours} giờ";
        return $"Còn {Math.Max(1, (int)Math.Ceiling(remaining.TotalMinutes))} phút";
    }
}
