namespace VinaFlash.Domain.Enums;

/// <summary>
/// Phân biệt Huy hiệu (đạt 1 lần) và Huân chương (nhiều bậc Đồng -> Bạc -> Vàng -> Kim cương).
/// </summary>
public enum AchievementKind
{
    Badge = 0,
    Medal = 1
}

public enum MedalTier
{
    None = 0,
    Bronze = 1,
    Silver = 2,
    Gold = 3,
    Diamond = 4
}

public enum RewardRarity
{
    Common = 0,
    Rare = 1,
    Epic = 2
}

public enum QuestPeriod
{
    Daily = 0,
    Weekly = 1,
    Monthly = 2
}

/// <summary>
/// Loại sự kiện tự động sinh ra cho Feed cộng đồng (Giai đoạn 8 — người dùng không tự viết bài).
/// </summary>
public enum ActivityEventType
{
    BadgeUnlocked = 0,
    MedalTierUp = 1,
    StreakMilestone = 2,
    UnitCompleted = 3,
    LeaguePromoted = 4,
    QuestCompleted = 5
}
