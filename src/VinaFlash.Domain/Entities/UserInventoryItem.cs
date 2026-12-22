using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Vật phẩm người dùng đang sở hữu trong túi đồ (mua từ Shop hoặc nhận từ Thành tích/Sự kiện/Quà).
/// </summary>
public sealed class UserInventoryItem : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid ShopItemId { get; set; }
    public ShopItem? ShopItem { get; set; }

    public int Quantity { get; set; }
    public DateTime? ExpiresAtUtc { get; set; }
}
