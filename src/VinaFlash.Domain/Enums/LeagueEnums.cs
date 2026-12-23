namespace VinaFlash.Domain.Enums;

/// <summary>
/// 5 hạng giải đấu tuần (League 2.0): Đồng -> Bạc -> Vàng -> Bạch kim -> Kim cương.
/// </summary>
public enum LeagueTier
{
    Bronze = 0,
    Silver = 1,
    Gold = 2,
    Platinum = 3,
    Diamond = 4
}

public enum LeagueOutcome
{
    Pending = 0,
    Promoted = 1,
    Stayed = 2,
    Demoted = 3,
    Disqualified = 4
}

public enum LeaderboardScope
{
    League = 0,
    Friends = 1,
    Monthly = 2,
    AllTime = 3
}

public enum AnomalyFlagStatus
{
    Open = 0,
    Dismissed = 1,
    ConfirmedViolation = 2
}
