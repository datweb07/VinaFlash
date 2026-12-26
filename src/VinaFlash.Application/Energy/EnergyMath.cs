namespace VinaFlash.Application.Energy;

/// <summary>Luật thuần, máy chủ và app dùng chung để hai bên không bao giờ tính khác nhau.</summary>
public static class EnergyMath
{
    public const int ComboFrom = 3;

    /// <summary>Sang ngày mới thì đầy lại. Đang có nhiều hơn mức đầy (mua, được thưởng) thì giữ nguyên phần dư.</summary>
    public static (int Balance, DateOnly RefilledOn, int Added) Refill(int balance, DateOnly refilledOn, DateOnly today, EnergyRules rules)
    {
        if (today <= refilledOn) return (balance, refilledOn, 0);
        int full = Math.Max(balance, rules.Max);
        return (full, today, full - balance);
    }

    /// <summary>Học bài này tốn bao nhiêu. Bài đã xong, bài đang học dở và bài đầu tiên của người mới đều miễn phí.</summary>
    public static int CostOf(EnergyRules rules, bool unlimited, bool completed, bool alreadyPaid, bool firstLessonEver) =>
        !rules.Enabled || unlimited || completed || alreadyPaid || firstLessonEver ? 0 : rules.LessonCost;

    /// <summary>Quà nhỏ khi đúng liên tiếp: 0 là không được lần này.</summary>
    public static int RollCombo(EnergyRules rules, int streak, int alreadyWon, Random random)
    {
        int room = rules.ComboMaxPerLesson - alreadyWon;
        if (!rules.Enabled || streak < ComboFrom || room <= 0 || random.Next(100) >= rules.ComboChancePercent) return 0;
        return Math.Min(room, random.Next(1, 4));
    }

    /// <summary>Máy khách chỉ được nhận quà hợp lý với số câu đúng nó đã gửi.</summary>
    public static int AcceptCombo(EnergyRules rules, int claimed, int correctCount, int wonToday) =>
        !rules.Enabled || correctCount < ComboFrom ? 0
            : Math.Max(0, Math.Min(Math.Min(claimed, rules.ComboMaxPerLesson), Math.Min((correctCount - ComboFrom + 1) * 3, rules.ComboMaxPerDay - wonToday)));

    /// <summary>0 giờ ngày mai theo múi giờ người học.</summary>
    public static DateTime NextRefillUtc(DateTime utcNow, string? timeZoneId, DateOnly refilledOn)
    {
        TimeZoneInfo zone;
        try
        {
            zone = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Ho_Chi_Minh" : timeZoneId);
        }
        catch (Exception ex) when (ex is TimeZoneNotFoundException or InvalidTimeZoneException)
        {
            zone = TimeZoneInfo.CreateCustomTimeZone("vn", TimeSpan.FromHours(7), "vn", "vn");
        }

        var tomorrow = DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, zone)).AddDays(1);
        if (refilledOn >= tomorrow) tomorrow = refilledOn.AddDays(1);
        var midnight = tomorrow.ToDateTime(TimeOnly.MinValue);
        // Vài nơi đổi giờ đúng nửa đêm nên 0 giờ không tồn tại
        while (zone.IsInvalidTime(midnight)) midnight = midnight.AddMinutes(30);
        return TimeZoneInfo.ConvertTimeToUtc(midnight, zone);
    }
}
