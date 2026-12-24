using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Nhật ký thông báo đã gửi để thực thi trần tối đa N thông báo/ngày và lịch sử hộp thông báo.
/// </summary>
public sealed class NotificationLog : BaseEntity
{
    public Guid UserId { get; set; }
    public NotificationCategory Category { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool WasDeliveredPush { get; set; }
    public DateOnly SentDateLocal { get; set; }
    public DateTime SentAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Đặt khi người dùng mở hộp thư; dùng để đếm số thông báo chưa đọc.</summary>
    public DateTime? ReadAtUtc { get; set; }
}
