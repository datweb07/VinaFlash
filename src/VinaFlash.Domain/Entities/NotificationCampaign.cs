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
    public string Status { get; set; } = "Draft"; // Draft, Scheduled, Sending, Sent, Cancelled
    public DateTime? ScheduledAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }
    public int TargetCount { get; set; }
    public int OpenedCount { get; set; }

    /// <summary>TargetCount là số người đã vào hộp thư; ba số dưới nói riêng về thông báo đẩy.</summary>
    public int PushedCount { get; set; }
    public int BlockedCount { get; set; }
    public int FailedCount { get; set; }
    public Guid CreatedByAdminId { get; set; }
}
