namespace VinaFlash.Application.Energy;

/// <summary>Mốc giờ tin được gần nhất: giờ thật và số mili giây kể từ lúc máy khởi động.</summary>
public sealed record ClockMark(DateTime Utc, long BootMilliseconds);

/// <summary>
/// Giờ dùng để đầy bình khi mất mạng. Người dùng chỉnh được đồng hồ nhưng không chỉnh được thời gian máy đã chạy,
/// nên trong cùng một lần khởi động ta tin thời gian đã chạy. Khởi động lại thì không kiểm được: chỉ cho tiến tối đa một ngày mỗi lần.
/// </summary>
public static class TrustedClock
{
    private static readonly TimeSpan Tolerance = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan MaxBlindJump = TimeSpan.FromDays(1);

    public static DateTime Read(ClockMark? last, DateTime deviceUtc, long bootMilliseconds)
    {
        if (last is null) return deviceUtc;
        if (bootMilliseconds >= last.BootMilliseconds)
        {
            var expected = last.Utc.AddMilliseconds(bootMilliseconds - last.BootMilliseconds);
            return (deviceUtc - expected).Duration() <= Tolerance ? deviceUtc : expected;
        }

        // Máy vừa khởi động lại
        if (deviceUtc < last.Utc) return last.Utc;
        return deviceUtc - last.Utc > MaxBlindJump ? last.Utc + MaxBlindJump : deviceUtc;
    }
}
