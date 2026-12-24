namespace VinaFlash.Application.Services;

public static class AppRoutes
{
    public const string Learn = "//learn";
    public const string Practice = "//practice";
    public const string Quests = "//quests";
    public const string League = "//league";
    public const string Social = "//social";

    /// <summary>Route tương đối của bản cũ, nay chuyển hướng sang tab mới để liên kết cũ không hỏng.</summary>
    public static readonly IReadOnlyDictionary<string, string> Legacy = new Dictionary<string, string>
    {
        ["leaderboard"] = League,
        ["trophy-quests"] = Quests,
        ["feed"] = Social
    };
}
