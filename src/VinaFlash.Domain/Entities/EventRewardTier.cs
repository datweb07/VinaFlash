using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public sealed class EventRewardTier : BaseEntity
{
    public Guid SeasonalEventId { get; set; }
    public int TierOrder { get; set; }
    public int RequiredCurrency { get; set; }
    public string Title { get; set; } = string.Empty;
    public EventRewardKind RewardKind { get; set; }
    public int RewardAmount { get; set; }
    public string? RewardItemCode { get; set; }

    public SeasonalEvent? SeasonalEvent { get; set; }
}
