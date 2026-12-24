using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Chiến dịch thông báo Admin 2.0 (nhắm nhóm đối tượng, lên lịch, theo dõi số lượng mở).
/// </summary>
public sealed class NotificationCampaign : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public string AudienceSegment { get; set; } = "All"; // All, Inactive3Days, StreakAtRisk, Active7Days
    public string Status { get; set; } = "Draft"; // Draft, Scheduled, Sent, Cancelled
    public DateTime? ScheduledAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public int TargetCount { get; set; }
    public int OpenedCount { get; set; }
    public Guid CreatedByAdminId { get; set; }
}
