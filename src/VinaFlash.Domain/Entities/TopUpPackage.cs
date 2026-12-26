using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Hàng bán bằng tiền: kim cương hoặc thời gian dùng Pro, Max. Sửa giá không ảnh hưởng đơn đã tạo vì đơn giữ bản chụp giá riêng.</summary>
public sealed class TopUpPackage : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int PriceVnd { get; set; }
    public int Gems { get; set; }

    public ProductKind Kind { get; set; }
    /// <summary>Chỉ có nghĩa khi Kind là Plan.</summary>
    public PlanTier Tier { get; set; }
    public int DurationDays { get; set; }

    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Chỉ tài khoản quản trị thấy, dùng để thử tiền thật.</summary>
    public bool AdminOnly { get; set; }
}
