using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Báo cáo vi phạm từ người dùng (tên hiển thị không phù hợp, spam, gian lận...) đưa vào hàng đợi kiểm duyệt Admin.
/// </summary>
public sealed class UserReport : BaseEntity
{
    public Guid ReporterUserId { get; set; }
    public Guid ReportedUserId { get; set; }
    public ReportReason Reason { get; set; }
    public string? Details { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Open;

    public Guid? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
