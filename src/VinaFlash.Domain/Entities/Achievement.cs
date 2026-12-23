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

    // Mở rộng Thành tích 2.0 (Huy hiệu / Huân chương nhiều bậc + Độ hiếm + Phần thưởng Claim)
    public AchievementKind Kind { get; set; } = AchievementKind.Badge;
    public RewardRarity Rarity { get; set; } = RewardRarity.Common;
    public int RewardCoins { get; set; }
    public int RewardGems { get; set; } = 5;
    public string? RewardItemCode { get; set; }

    public int? BronzeThreshold { get; set; }
    public int? SilverThreshold { get; set; }
    public int? GoldThreshold { get; set; }
    public int? DiamondThreshold { get; set; }

    public ICollection<UserAchievement> UserAchievements { get; set; } = new List<UserAchievement>();
}
