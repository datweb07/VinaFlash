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
