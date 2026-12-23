using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Danh hiệu hiển thị dưới tên trên hồ sơ người học (mở khóa mặc định hoặc qua Shop/Thành tích/Sự kiện).
/// </summary>
public sealed class ProfileTitle : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public AvatarUnlockSource UnlockSource { get; set; } = AvatarUnlockSource.FreeDefault;
    public string? ShopItemCode { get; set; }
    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
