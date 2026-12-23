using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Nhiệm vụ chung hằng tuần giữa cặp bạn bè (Friends Quest), ví dụ cùng kiếm 200 XP trong tuần ISO.
/// </summary>
public sealed class FriendsQuest : BaseEntity
{
    public Guid UserAId { get; set; }
    public Guid UserBId { get; set; }
    public string WeekKey { get; set; } = string.Empty;

    public string Title { get; set; } = string.Empty;
    public int TargetXp { get; set; } = 200;
    public int UserAXp { get; set; }
    public int UserBXp { get; set; }

    public int RewardCoins { get; set; } = 40;
    public int RewardGems { get; set; } = 5;

    public bool UserAClaimed { get; set; }
    public bool UserBClaimed { get; set; }
    public FriendsQuestStatus Status { get; set; } = FriendsQuestStatus.Active;
}
