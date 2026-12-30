namespace VinaFlash.Domain.Entities;

/// <summary>
/// Số lượt đã gọi một mô hình trong một ngày giờ Thái Bình Dương. Google đếm hạn mức miễn phí theo cả dự án, theo ngày đó,
/// nên bảng này nằm trong database: máy chủ ngủ dậy vẫn còn số.
/// </summary>
public sealed class AiModelDay
{
    public string Model { get; set; } = string.Empty;
    public DateOnly Day { get; set; }
    public int Used { get; set; }
    /// <summary>Đầu phút đang đếm và số lượt trong phút đó.</summary>
    public DateTime MinuteUtc { get; set; }
    public int MinuteUsed { get; set; }
    /// <summary>Đang được nghỉ tới lúc này vì vừa lỗi hoặc bị Google báo hết lượt.</summary>
    public DateTime? RestUntilUtc { get; set; }
    /// <summary>Số lần phải lùi khỏi mô hình này: hết lượt, đang nghỉ hoặc hỏng.</summary>
    public int Fallbacks { get; set; }
}

/// <summary>Một lần gọi mô hình, chỉ để tính độ trễ. Không ghi ai gọi và gọi gì.</summary>
public sealed class AiModelCall
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Model { get; set; } = string.Empty;
    public DateTime AtUtc { get; set; }
    public string Outcome { get; set; } = string.Empty;
    public int? FirstTextMs { get; set; }
    public int TotalMs { get; set; }
}

/// <summary>Một điều ngắn Bông nhớ về người học. Người học xem và xóa được từng điều.</summary>
public sealed class AiMemory
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
}
