namespace VinaFlash.Domain.Enums;

public enum GiftStatus
{
    Pending = 0,
    Opened = 1,
    Expired = 2
}

/// <summary>
/// Phần thưởng khi mở quà từ bạn bè.
/// Tuyệt đối KHÔNG có Gem (kim cương) để chống buôn bán tài khoản và farm kim cương qua tài khoản phụ.
/// </summary>
public enum GiftRewardKind
{
    Coins = 0,
    XpBoost = 1,
    StreakFreeze = 2
}

public enum FriendsQuestStatus
{
    Active = 0,
    Completed = 1,
    Expired = 2
}
