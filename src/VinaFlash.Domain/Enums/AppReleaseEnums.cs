namespace VinaFlash.Domain.Enums;

public enum AppReleaseState
{
    /// <summary>Vừa lấy từ GitHub về, đang chờ người quản trị quyết định.</summary>
    New = 0,
    Announced = 1,
    Held = 2,
    Recalled = 3
}

public enum UpdateNudge
{
    Gentle = 0,
    Recommended = 1,
    Required = 2
}

public enum StoreListingState
{
    Preparing = 0,
    InReview = 1,
    Rejected = 2,
    Open = 3,
    Removed = 4
}
