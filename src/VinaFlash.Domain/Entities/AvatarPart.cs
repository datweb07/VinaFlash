using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Một bộ phận/lớp trang phục của nhân vật Avatar (nền, thân, mặt, tóc, mũ, phụ kiện, khung).
/// Mở khóa miễn phí mặc định hoặc thông qua Shop / Thành tích / Sự kiện.
/// </summary>
public sealed class AvatarPart : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public AvatarLayerType Layer { get; set; }
    public string AssetKey { get; set; } = string.Empty;
    public string PrimaryColorHex { get; set; } = "#58CC02";
    public string SecondaryColorHex { get; set; } = "#1CB0F6";

    public AvatarUnlockSource UnlockSource { get; set; } = AvatarUnlockSource.FreeDefault;
    public string? ShopItemCode { get; set; }
    public string? RequiredAchievementCode { get; set; }

    public bool IsDefault { get; set; }
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
}
