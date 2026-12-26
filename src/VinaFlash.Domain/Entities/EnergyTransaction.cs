using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Sổ năng lượng chỉ thêm, không sửa. Khóa chống trùng là duy nhất trên toàn hệ thống.</summary>
public sealed class EnergyTransaction : BaseEntity
{
    public Guid UserId { get; set; }

    /// <summary>Dương là cộng, âm là trừ. Bằng 0 khi chỉ ghi nhận, ví dụ lượt học của ngày hôm trước.</summary>
    public int Amount { get; set; }
    public int BalanceAfter { get; set; }
    public EnergyReason Reason { get; set; }
    public Guid? LessonId { get; set; }

    /// <summary>Ngày của người học lúc việc xảy ra, để tính giới hạn theo ngày.</summary>
    public DateOnly DateLocal { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Note { get; set; }
}
