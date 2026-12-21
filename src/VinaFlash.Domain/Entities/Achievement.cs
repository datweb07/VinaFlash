using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public class Achievement : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string IconName { get; set; } = "star";
    public AchievementRuleType RuleType { get; set; }
    public int Threshold { get; set; }
    public bool IsActive { get; set; } = true;

    public ICollection<UserAchievement> UserAchievements { get; set; } = new List<UserAchievement>();
}
