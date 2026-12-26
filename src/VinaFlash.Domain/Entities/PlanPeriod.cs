using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Một khoảng thời gian dùng gói. Các khoảng của một người nối tiếp nhau, không chồng lên nhau.</summary>
public sealed class PlanPeriod : BaseEntity
{
    public Guid UserId { get; set; }
    public PlanTier Tier { get; set; }
    public PlanSource Source { get; set; }
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public Guid? OrderId { get; set; }

    /// <summary>Đã bị thu hồi hoặc đổi sang gói khác từ lúc này.</summary>
    public DateTime? RevokedAtUtc { get; set; }

    /// <summary>Mỗi đơn hàng, mỗi lần dùng thử, mỗi lần tặng chỉ sinh đúng một khoảng.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Note { get; set; }
}
