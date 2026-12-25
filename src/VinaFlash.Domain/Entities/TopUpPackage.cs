using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Gói kim cương bán bằng tiền. Sửa giá không ảnh hưởng đơn đã tạo vì đơn giữ bản chụp giá riêng.</summary>
public sealed class TopUpPackage : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public int PriceVnd { get; set; }
    public int Gems { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>Chỉ tài khoản quản trị thấy, dùng để thử tiền thật.</summary>
    public bool AdminOnly { get; set; }
}
