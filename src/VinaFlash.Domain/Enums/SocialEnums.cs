namespace VinaFlash.Domain.Enums;

public enum FriendshipStatus
{
    Pending = 0,
    Accepted = 1,
    Blocked = 2
}

public enum ReportReason
{
    InappropriateName = 0,
    Harassment = 1,
    Spam = 2,
    Cheating = 3,
    Other = 4
}

public enum ReportStatus
{
    Open = 0,
    Reviewed = 1,
    Dismissed = 2,
    ActionTaken = 3
}

/// <summary>Câu AI bị báo nằm ở đâu.</summary>
public enum AiReportSource
{
    Bong = 0,
    Roleplay = 1,
    Explanation = 2
}

public enum AiReportReason
{
    Offensive = 0,
    Harmful = 1,
    Wrong = 2,
    Other = 3
}
