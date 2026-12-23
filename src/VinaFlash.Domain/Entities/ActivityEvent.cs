using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sự kiện hoạt động do HỆ THỐNG TỰ ĐĂNG (không có nội dung văn bản tự do do user gõ) phục vụ Feed cộng đồng (GĐ8).
/// </summary>
public sealed class ActivityEvent : BaseEntity
{
    public Guid UserId { get; set; }
    public ActivityEventType EventType { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public ProfileVisibility Visibility { get; set; } = ProfileVisibility.Private;

    /// <summary>
    /// Khóa chống trùng (ví dụ "badge:{userId}:{code}:{tier}") để không spam Feed.
    /// </summary>
    public string DedupeKey { get; set; } = string.Empty;
}
