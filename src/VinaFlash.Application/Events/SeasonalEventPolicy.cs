using System.Globalization;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Events;

/// <summary>
/// Quy tắc thuần Application (0 dependency DB/UI) cho Sự kiện theo mùa:
/// - Kiểm tra ranh giới thời gian nửa mở [StartsAtUtc, EndsAtUtc) theo múi giờ & công tắc khẩn cấp.
/// - Chọn theme chính xác định khi nhiều sự kiện chồng nhau.
/// - Kiểm định độ tương phản màu WCAG AA (>= 4.5:1) trước khi xuất bản theme từ Admin.
/// - Danh sách 11 mẫu lịch lễ hội Việt Nam chuẩn AA.
/// </summary>
public static class SeasonalEventPolicy
{
    public const double WcagAaNormalTextMinContrast = 4.5;

    /// <summary>Sau khi kết thúc còn 72 giờ để nhận phần thưởng đã đạt.</summary>
    public static readonly TimeSpan ClaimGrace = TimeSpan.FromHours(72);

    /// <summary>Vật phẩm rơi ra khi qua một bài và khi xong một phiên luyện.</summary>
    public const int LessonDrop = 5;
    public const int PracticeDrop = 3;

    public static bool CanStillClaim(
        DateTime startsAtUtc, DateTime endsAtUtc, SeasonalEventStatus status, bool isEmergencyDisabled, DateTime utcNow) =>
        IsEventActiveAt(startsAtUtc, endsAtUtc, status, isEmergencyDisabled, utcNow) ||
        (!isEmergencyDisabled && status is SeasonalEventStatus.Active or SeasonalEventStatus.Scheduled or SeasonalEventStatus.Ended &&
         NormalizeUtc(utcNow) >= NormalizeUtc(endsAtUtc) && NormalizeUtc(utcNow) < NormalizeUtc(endsAtUtc) + ClaimGrace);

    /// <summary>
    /// Sự kiện chỉ hoạt động trong khoảng nửa mở [StartsAtUtc, EndsAtUtc),
    /// chưa bị tắt khẩn cấp và không ở trạng thái Draft/Ended.
    /// </summary>
    public static bool IsEventActiveAt(
        DateTime startsAtUtc,
        DateTime endsAtUtc,
        SeasonalEventStatus status,
        bool isEmergencyDisabled,
        DateTime utcNow)
    {
        if (isEmergencyDisabled) return false;
        if (status is SeasonalEventStatus.Draft or SeasonalEventStatus.Ended or SeasonalEventStatus.EmergencyDisabled)
            return false;
        if (endsAtUtc <= startsAtUtc) return false;

        var now = NormalizeUtc(utcNow);
        var start = NormalizeUtc(startsAtUtc);
        var end = NormalizeUtc(endsAtUtc);

        return now >= start && now < end;
    }

    /// <summary>
    /// Quy đổi mốc thời gian địa phương theo TimeZoneId sang UTC để tạo lịch sự kiện chính xác.
    /// </summary>
    public static DateTime ConvertLocalWallClockToUtc(DateTime localUnspecified, string timeZoneId)
    {
        TimeZoneInfo tz;
        try
        {
            tz = TimeZoneInfo.FindSystemTimeZoneById(string.IsNullOrWhiteSpace(timeZoneId) ? "Asia/Ho_Chi_Minh" : timeZoneId);
        }
        catch
        {
            tz = TimeZoneInfo.CreateCustomTimeZone("ICT", TimeSpan.FromHours(7), "Vietnam", "Vietnam");
        }

        var wall = DateTime.SpecifyKind(localUnspecified, DateTimeKind.Unspecified);
        return TimeZoneInfo.ConvertTimeToUtc(wall, tz);
    }

    /// <summary>
    /// Khi nhiều sự kiện diễn ra chồng nhau (ví dụ Tết Nguyên đán & Valentine),
    /// chọn theme chính theo: Priority cao nhất -> StartsAtUtc mới nhất -> Code tăng dần.
    /// </summary>
    public static SeasonalEventSummaryDto? SelectPrimaryThemeEvent(IEnumerable<SeasonalEventSummaryDto> activeEvents)
    {
        return activeEvents
            .OrderByDescending(e => e.Priority)
            .ThenByDescending(e => e.StartsAtUtc)
            .ThenBy(e => e.Code, StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault();
    }

    /// <summary>
    /// Kiểm tra bộ màu Light/Dark của theme sự kiện có đạt chuẩn WCAG AA (>= 4.5:1)
    /// khi chữ trắng hiển thị trên nút AccentLight và chữ tối trên nền AccentDark (hoặc ngược lại).
    /// </summary>
    public static (bool IsValid, string? ErrorMessage) ValidateThemeWcagAA(
        string accentHexLight,
        string accentHexDark,
        string surfaceTintHexLight,
        string surfaceTintHexDark)
    {
        if (!TryParseHexColor(accentHexLight, out var al) ||
            !TryParseHexColor(accentHexDark, out var ad) ||
            !TryParseHexColor(surfaceTintHexLight, out var sl) ||
            !TryParseHexColor(surfaceTintHexDark, out var sd))
        {
            return (false, "Mã màu theme phải có định dạng hợp lệ #RRGGBB.");
        }

        // Light mode: chữ trắng (#FFFFFF) trên AccentLight phải đạt >= 4.5:1
        double lightAccentContrast = ComputeContrastRatio(al, (255, 255, 255));
        if (lightAccentContrast < WcagAaNormalTextMinContrast)
        {
            return (false, $"Màu nhấn Light ({accentHexLight}) trên nền chữ trắng chỉ đạt độ tương phản {lightAccentContrast:F2}:1 (cần >= 4.5:1 theo WCAG AA).");
        }

        // Light mode: chữ tối (#1A1F25) trên SurfaceTintLight phải đạt >= 4.5:1
        double lightTintContrast = ComputeContrastRatio(sl, (26, 31, 37));
        if (lightTintContrast < WcagAaNormalTextMinContrast)
        {
            return (false, $"Nền phủ Light ({surfaceTintHexLight}) không đủ tương phản với chữ tối ({lightTintContrast:F2}:1 < 4.5:1).");
        }

        // Dark mode: chữ tối (#11161A) trên AccentDark HOẶC chữ trắng trên AccentDark phải đạt >= 4.5:1
        double darkAccentBest = Math.Max(
            ComputeContrastRatio(ad, (17, 22, 26)),
            ComputeContrastRatio(ad, (255, 255, 255)));
        if (darkAccentBest < WcagAaNormalTextMinContrast)
        {
            return (false, $"Màu nhấn Dark ({accentHexDark}) không đạt WCAG AA ({darkAccentBest:F2}:1 < 4.5:1).");
        }

        // Dark mode: chữ sáng (#F4F7FA) trên SurfaceTintDark phải đạt >= 4.5:1
        double darkTintContrast = ComputeContrastRatio(sd, (244, 247, 250));
        if (darkTintContrast < WcagAaNormalTextMinContrast)
        {
            return (false, $"Nền phủ Dark ({surfaceTintHexDark}) không đủ tương phản với chữ sáng ({darkTintContrast:F2}:1 < 4.5:1).");
        }

        return (true, null);
    }

    public static double ComputeContrastRatio((byte R, byte G, byte B) c1, (byte R, byte G, byte B) c2)
    {
        double l1 = RelativeLuminance(c1);
        double l2 = RelativeLuminance(c2);
        double lighter = Math.Max(l1, l2);
        double darker = Math.Min(l1, l2);
        return (lighter + 0.05) / (darker + 0.05);
    }

    public static bool TryParseHexColor(string? hex, out (byte R, byte G, byte B) rgb)
    {
        rgb = default;
        if (string.IsNullOrWhiteSpace(hex)) return false;
        string clean = hex.Trim();
        if (clean.StartsWith('#')) clean = clean[1..];
        if (clean.Length != 6) return false;

        if (!byte.TryParse(clean[0..2], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte r)) return false;
        if (!byte.TryParse(clean[2..4], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte g)) return false;
        if (!byte.TryParse(clean[4..6], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out byte b)) return false;

        rgb = (r, g, b);
        return true;
    }

    /// <summary>
    /// 11 mẫu lịch sự kiện theo mùa dành cho người học Việt Nam (đều đã kiểm định đạt chuẩn WCAG AA).
    /// </summary>
    public static IReadOnlyList<VietnameseHolidayTemplateDto> GetVietnameseHolidayTemplates() =>
    [
        new("xmas", "Giáng sinh An lành", "15/12 - 26/12", "snowflake", "Bông Tuyết", "❄️",
            new("xmas", "Mùa Giáng sinh VinaFlash", "Thu thập Bông Tuyết đổi quà mùa đông!", "#B91C1C", "#4ADE80", "#FEF2F2", "#1F2937", "santa_hat", "bells")),
        new("new_year", "Chào Tết Dương lịch", "29/12 - 03/01", "firework", "Pháo Hoa", "🎆",
            new("new_year", "Khởi đầu năm mới rực rỡ", "Săn Pháo Hoa mở quà đầu năm!", "#1D4ED8", "#60A5FA", "#EFF6FF", "#1E293B", "party_hat", "chime")),
        new("tet_nguyen_dan", "Tết Nguyên đán Sum vầy", "25 Chạp - Mùng 7 Tết", "banh_chung", "Bánh Chưng", "🧧",
            new("tet_nguyen_dan", "Du Xuân cùng VinaFlash", "Học mỗi ngày gom Bánh Chưng nhận Lì Xì!", "#B91C1C", "#FACC15", "#FFFBEB", "#2B1818", "tet_non_la", "tet_drum")),
        new("valentine", "Lễ Tình nhân 14/2", "11/02 - 16/02", "rose", "Hoa Hồng", "🌹",
            new("valentine", "Ngọt ngào tiếng Anh 14/2", "Gom Hoa Hồng đổi khung đại diện giới hạn!", "#BE185D", "#F472B6", "#FDF2F8", "#2E1A26", "heart_headband", "chime")),
        new("womens_day_8_3", "Quốc tế Phụ nữ 8/3", "05/03 - 10/03", "tulip", "Hoa Tulip", "🌷",
            new("womens_day_8_3", "Tôn vinh phái đẹp 8/3", "Thu thập Hoa Tulip nhận danh hiệu đặc biệt!", "#9D174D", "#F9A8D4", "#FDF2F8", "#2B1924", "flower_crown", "chime")),
        new("reunification_30_4", "Đại lễ 30/4 - 1/5", "27/04 - 03/05", "gold_star", "Sao Vàng", "⭐",
            new("reunification_30_4", "Tự hào 30/4 - 1/5", "Học vui kỳ nghỉ lễ, tích Sao Vàng đổi quà!", "#B91C1C", "#FDE047", "#FEF2F2", "#291A1A", "star_cap", "default")),
        new("childrens_day_1_6", "Quốc tế Thiếu nhi 1/6", "29/05 - 03/06", "pinwheel", "Chong Chóng", "🎡",
            new("childrens_day_1_6", "Vui hè rực rỡ 1/6", "Quay Chong Chóng nhận quà dễ thương!", "#0369A1", "#38BDF8", "#F0F9FF", "#162636", "propeller_hat", "chime")),
        new("mid_autumn", "Tết Trung thu Trăng rằm", "10/08 - 17/08 Âm lịch", "lantern", "Đèn Lồng", "🏮",
            new("mid_autumn", "Đêm hội Trăng rằm", "Thắp sáng Đèn Lồng, rước quà Trung thu!", "#B45309", "#FBBF24", "#FFFBEB", "#2B2114", "lantern_crown", "tet_drum")),
        new("vn_womens_day_20_10", "Phụ nữ Việt Nam 20/10", "17/10 - 22/10", "lotus", "Hoa Sen", "🪷",
            new("vn_womens_day_20_10", "Rạng rỡ 20/10", "Gom Hoa Sen nhận khung Sen Vàng sự kiện!", "#A21CAF", "#E879F9", "#FAF5FF", "#28182E", "lotus_pin", "chime")),
        new("teachers_day_20_11", "Nhà giáo Việt Nam 20/11", "17/11 - 22/11", "chalk", "Bông Hoa Điểm 10", "📚",
            new("teachers_day_20_11", "Tri ân Thầy Cô 20/11", "Chinh phục bài học hoàn hảo gom điểm 10!", "#0F766E", "#2DD4BF", "#F0FDFA", "#132A28", "grad_cap", "default")),
        new("halloween", "Lễ hội Halloween", "26/10 - 02/11", "pumpkin", "Bí Ngô", "🎃",
            new("halloween", "Đêm hội Bí Ngô tiếng Anh", "Săn Bí Ngô đổi phụ kiện bí ẩn!", "#C2410C", "#FB923C", "#FFF7ED", "#291C14", "witch_hat", "bells"))
    ];

    private static double RelativeLuminance((byte R, byte G, byte B) c)
    {
        double r = Linearize(c.R / 255.0);
        double g = Linearize(c.G / 255.0);
        double b = Linearize(c.B / 255.0);
        return 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }

    private static double Linearize(double channel) =>
        channel <= 0.03928 ? channel / 12.92 : Math.Pow((channel + 0.055) / 1.055, 2.4);

    private static DateTime NormalizeUtc(DateTime dt) => dt.Kind == DateTimeKind.Local
        ? dt.ToUniversalTime()
        : DateTime.SpecifyKind(dt, DateTimeKind.Utc);

    /// <summary>
    /// Giờ nhắc "sự kiện sắp kết thúc": trước 24 giờ, nhưng không đánh thức ai. Rơi vào 21:00 - 08:00
    /// thì dời sớm về 20:00 của buổi tối liền trước. Giờ tính theo múi giờ của <paramref name="endsAt"/>.
    /// </summary>
    public static DateTimeOffset ReminderTime(DateTimeOffset endsAt)
    {
        var at = endsAt.AddHours(-24);
        if (at.Hour is >= 8 and < 21) return at;
        var evening = new DateTimeOffset(at.Year, at.Month, at.Day, 20, 0, 0, at.Offset);
        return at.Hour >= 21 ? evening : evening.AddDays(-1);
    }
}
