using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Một câu AI viết mà người học báo là không ổn. Giữ bản chép của câu, vì cuộc trò chuyện gốc có thể bị xóa trước khi có người xem.</summary>
public sealed class AiReport : BaseEntity
{
    public Guid UserId { get; set; }
    public AiReportSource Source { get; set; }
    /// <summary>Tin nhắn trong cuộc trò chuyện, hoặc câu trong bài học nếu báo lời giải thích.</summary>
    public Guid SubjectId { get; set; }
    public AiReportReason Reason { get; set; }
    public string AiText { get; set; } = string.Empty;
    /// <summary>Câu người học viết ngay trước đó.</summary>
    public string? AskedText { get; set; }
    public ReportStatus Status { get; set; } = ReportStatus.Open;
    public Guid? ReviewedByAdminId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
}
