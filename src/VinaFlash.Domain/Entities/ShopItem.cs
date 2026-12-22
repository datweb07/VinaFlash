using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Vật phẩm mở bán trong Cửa hàng (Streak Freeze, XP Boost, phụ kiện Avatar, khung, danh hiệu, vật phẩm sự kiện...).
/// </summary>
public sealed class ShopItem : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public ShopItemCategory Category { get; set; }
    public CurrencyType Currency { get; set; }
    public int Price { get; set; }

    /// <summary>
    /// Giới hạn tổng số lần mua trên mỗi người dùng (null = không giới hạn trọn đời).
    /// </summary>
    public int? MaxPerUser { get; set; }

    /// <summary>
    /// Giới hạn số lượng tối đa đang sở hữu cùng lúc trong túi đồ (ví dụ tối đa 2 Khiên bảo vệ chuỗi).
    /// </summary>
    public int? MaxOwnedQuantity { get; set; }

    /// <summary>
    /// Thời lượng hiệu lực tính bằng phút nếu là vật phẩm kích hoạt (ví dụ XP Boost 15 phút).
    /// </summary>
    public int? DurationMinutes { get; set; }

    public string IconKey { get; set; } = "item_chest";
    public DateTime? StartsAtUtc { get; set; }
    public DateTime? EndsAtUtc { get; set; }
    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }

    public ICollection<UserInventoryItem> InventoryItems { get; set; } = new List<UserInventoryItem>();
}
