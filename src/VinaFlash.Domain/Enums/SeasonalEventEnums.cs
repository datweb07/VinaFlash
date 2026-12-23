namespace VinaFlash.Domain.Enums;

public enum SeasonalEventStatus
{
    Draft = 0,
    Scheduled = 1,
    Active = 2,
    Ended = 3,
    EmergencyDisabled = 4
}

public enum EventTaskRuleType
{
    LessonsCompleted = 0,
    XpEarned = 1,
    PerfectLessons = 2,
    SpeakingCompleted = 3,
    PracticeSessions = 4
}

public enum EventRewardKind
{
    Coins = 0,
    Gems = 1,
    ShopItem = 2,
    AvatarPart = 3,
    Title = 4
}
