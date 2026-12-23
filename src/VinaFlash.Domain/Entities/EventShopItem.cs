using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public sealed class EventShopItem : BaseEntity
{
    public Guid SeasonalEventId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int CostEventCurrency { get; set; }
    public int? MaxPurchasesPerUser { get; set; }
    public int SortOrder { get; set; }
    public EventRewardKind RewardKind { get; set; }
    public int RewardAmount { get; set; }
    public string? RewardItemCode { get; set; }

    public SeasonalEvent? SeasonalEvent { get; set; }
}
