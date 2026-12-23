using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Tiến độ và trạng thái nhận thưởng (Claim) của từng nhiệm vụ theo chu kỳ (PeriodKey: yyyy-MM-dd / yyyy-Www / yyyy-MM).
/// </summary>
public sealed class UserQuestProgress : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid QuestDefinitionId { get; set; }
    public QuestDefinition? QuestDefinition { get; set; }

    public string PeriodKey { get; set; } = string.Empty;
    public int CurrentValue { get; set; }
    public bool IsCompleted { get; set; }
    public bool IsClaimed { get; set; }
    public DateTime? ClaimedAtUtc { get; set; }
}
