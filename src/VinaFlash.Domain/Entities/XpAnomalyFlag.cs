using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Cờ cảnh báo bất thường XP/giờ để Admin xem xét và loại khỏi League nếu xác nhận gian lận.
/// </summary>
public sealed class XpAnomalyFlag : BaseEntity
{
    public Guid UserId { get; set; }
    public string WeekKey { get; set; } = string.Empty;
    public int XpInWindow { get; set; }
    public int ThresholdXpPerHour { get; set; }
    public string Reason { get; set; } = string.Empty;
    public AnomalyFlagStatus Status { get; set; } = AnomalyFlagStatus.Open;

    public Guid? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
