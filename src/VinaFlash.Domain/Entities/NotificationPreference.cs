using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Tùy chọn thông báo cá nhân của người học (bật/tắt từng loại, giờ yên tĩnh, trần tối đa N thông báo/ngày).
/// </summary>
public sealed class NotificationPreference : BaseEntity
{
    public Guid UserId { get; set; }
    public bool DailyReminderEnabled { get; set; } = true;
    public string DailyReminderTimeLocal { get; set; } = "20:00";
    public bool StreakAtRiskEnabled { get; set; } = true;
    public bool FriendSocialEnabled { get; set; } = true;
    public bool SeasonalEventsEnabled { get; set; } = true;
    public bool LeagueResultsEnabled { get; set; } = true;

    public bool QuietHoursEnabled { get; set; } = true;
    public string QuietHoursStartLocal { get; set; } = "22:00";
    public string QuietHoursEndLocal { get; set; } = "07:00";

    /// <summary>
    /// Quy tắc nhẹ nhàng: tối đa N thông báo/ngày (mặc định 3, tối đa 5).
    /// </summary>
    public int MaxNotificationsPerDay { get; set; } = 3;

    public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
}
