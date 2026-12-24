using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Một ngày bị bỏ lỡ được khiên giữ chuỗi che, để lịch chuỗi ngày hiển thị đúng.</summary>
public class StreakFreezeUsage : BaseEntity
{
    public Guid UserId { get; set; }
    public DateOnly DateLocal { get; set; }
}
