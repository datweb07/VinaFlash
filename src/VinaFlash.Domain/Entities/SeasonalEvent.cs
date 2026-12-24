using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sự kiện theo mùa (Giáng sinh, Tết Nguyên đán, Trung thu, 8/3, 20/10, 1/6...).
/// Hết hạn sẽ tự ẩn trên ứng dụng nhưng vật phẩm/huy hiệu người dùng đã nhận vẫn được giữ vĩnh viễn.
/// </summary>
public sealed class SeasonalEvent : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";

    /// <summary>
    /// Độ ưu tiên khi nhiều sự kiện diễn ra chồng nhau (số lớn hơn sẽ làm theme chính).
    /// </summary>
    public int Priority { get; set; } = 10;

    public SeasonalEventStatus Status { get; set; } = SeasonalEventStatus.Draft;

    /// <summary>
    /// Công tắc tắt khẩn cấp từ Admin (ghi đè trạng thái lịch ngay lập tức).
    /// </summary>
    public bool IsEmergencyDisabled { get; set; }

    // Vật phẩm / tiền tệ sự kiện (Bánh chưng, Bông tuyết, Đèn lồng...)
    public string CurrencyCode { get; set; } = string.Empty;
    public string CurrencyName { get; set; } = string.Empty;
    public string CurrencyEmoji { get; set; } = string.Empty;

    // Cấu hình giao diện từ server (Remote Theme Config - đảm bảo đạt WCAG AA)
    public string BannerTitle { get; set; } = string.Empty;
    public string BannerSubtitle { get; set; } = string.Empty;
    public string AccentHexLight { get; set; } = "#0B7A4B";
    public string AccentHexDark { get; set; } = "#58CC02";
    public string SurfaceTintHexLight { get; set; } = "#EAF8F0";
    public string SurfaceTintHexDark { get; set; } = "#1B2E24";
    public string MascotHatKey { get; set; } = "none";
    public string SoundThemeKey { get; set; } = "default";

    public ICollection<EventTask> Tasks { get; set; } = new List<EventTask>();
    public ICollection<EventRewardTier> RewardTiers { get; set; } = new List<EventRewardTier>();
    public ICollection<EventShopItem> ShopItems { get; set; } = new List<EventShopItem>();
    public ICollection<EventDailyGift> DailyGifts { get; set; } = new List<EventDailyGift>();
}
