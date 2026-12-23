using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public sealed class EventTask : BaseEntity
{
    public Guid SeasonalEventId { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public EventTaskRuleType RuleType { get; set; }
    public int TargetValue { get; set; }
    public int CurrencyReward { get; set; }
    public int SortOrder { get; set; }

    public SeasonalEvent? SeasonalEvent { get; set; }
}
