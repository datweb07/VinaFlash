namespace VinaFlash.Domain.Enums;

/// <summary>
/// Các nhóm tình huống nhập vai cho AI Gia sư (Giai đoạn 15).
/// </summary>
public enum AiTutorScenarioCategory
{
    CafeOrdering = 0,
    AskingDirections = 1,
    JobInterview = 2,
    TravelHotel = 3,
    DailySmallTalk = 4
}

public enum AiTutorSessionStatus
{
    Active = 0,
    Completed = 1,
    ClosedByModeration = 2
}

public enum AiTutorRole
{
    System = 0,
    Assistant = 1,
    User = 2
}

public enum AiModerationOutcome
{
    Allowed = 0,
    BlockedSensitivePii = 1,
    BlockedUnsafeContent = 2,
    BlockedOffTopic = 3
}
