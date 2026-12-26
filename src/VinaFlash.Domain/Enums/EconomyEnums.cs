namespace VinaFlash.Domain.Enums;

/// <summary>
/// Hai loại tiền tệ trong kinh tế VinaFlash:
/// Coin (xu, kiếm đều đặn khi học) và Gem (kim cương, hiếm, chỉ nhận qua thành tích/mốc/sự kiện).
/// </summary>
public enum CurrencyType
{
    Coin = 0,
    Gem = 1
}

/// <summary>
/// Phân loại vật phẩm trong cửa hàng.
/// Luôn thêm giá trị mới ở cuối enum để giữ tương thích schema DB.
/// </summary>
public enum ShopItemCategory
{
    StreakFreeze = 0,
    XpBoost = 1,
    AvatarPart = 2,
    Frame = 3,
    Title = 4,
    EventItem = 5,
    Gift = 6
}

/// <summary>
/// Lý do ghi sổ cái bất biến (WalletTransaction) để truy vết & đối soát chống gian lận.
/// </summary>
public enum WalletTransactionReason
{
    LessonCompleted = 0,
    PerfectLessonBonus = 1,
    DailyGoalReached = 2,
    StreakMilestone = 3,
    AchievementUnlocked = 4,
    QuestReward = 5,
    ShopPurchase = 6,
    EventReward = 7,
    AdminAdjustment = 8,
    Refund = 9,
    GiftSent = 10,
    GiftOpened = 11,
    FriendsQuestReward = 12,
    LeagueReward = 13,
    UnitChest = 14,
    TopUp = 15,
    TopUpRefund = 16,
    EnergyRefill = 17
}
