using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Rewards;

/// <summary>
/// Các loại sự kiện phần thưởng trong hệ sinh thái VinaFlash.
/// Thêm giá trị mới ở cuối enum để không phá vỡ dữ liệu pending đã lưu ở SQLite local.
/// </summary>
public enum RewardEventType
{
    XpGained = 0,
    LessonCompleted = 1,
    DailyGoalReached = 2,
    StreakMilestone = 3,
    BadgeUnlocked = 4,
    MedalUnlocked = 5,
    CoinsReceived = 6,
    GemsReceived = 7,
    ItemReceived = 8,
    GiftReceived = 9,
    LeagueChanged = 10,
    AvatarUnlocked = 11,
    EventReward = 12
}

/// <summary>
/// Đại diện cho một sự kiện ăn mừng phần thưởng đi qua <see cref="IRewardQueue"/>.
/// Thiết kế bất biến (record) để an toàn đa luồng và dễ serialize xuống SQLite local.
/// </summary>
public sealed record RewardEvent
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public RewardEventType Type { get; init; }
    public string Title { get; init; } = string.Empty;
    public string? Subtitle { get; init; }
    public int Amount { get; init; }
    public string? BadgeOrItemCode { get; init; }
    public string? IconKey { get; init; }
    public int Priority { get; init; }
    public string? MergeKey { get; init; }

    /// <summary>
    /// True khi phần thưởng được ghi nhận tạm thời lúc offline (chưa có xác nhận từ server).
    /// UI sẽ hiển thị nhãn "Chờ xác nhận" thay vì khẳng định số dư chính thức.
    /// </summary>
    public bool IsProvisional { get; init; }

    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public string? MetadataJson { get; init; }

    /// <summary>
    /// Độ ưu tiên mặc định: số càng nhỏ phát trước để mạch cảm xúc tự nhiên
    /// (Hoàn thành bài -> Nhận XP -> Mục tiêu ngày -> Streak -> Xu/Kim cương -> Huy hiệu -> Quà -> League).
    /// </summary>
    public static int GetDefaultPriority(RewardEventType type) => type switch
    {
        RewardEventType.LessonCompleted => 10,
        RewardEventType.XpGained => 20,
        RewardEventType.DailyGoalReached => 30,
        RewardEventType.StreakMilestone => 40,
        RewardEventType.CoinsReceived => 50,
        RewardEventType.GemsReceived => 55,
        RewardEventType.BadgeUnlocked => 60,
        RewardEventType.MedalUnlocked => 65,
        RewardEventType.ItemReceived => 70,
        RewardEventType.AvatarUnlocked => 75,
        RewardEventType.GiftReceived => 80,
        RewardEventType.EventReward => 85,
        RewardEventType.LeagueChanged => 90,
        _ => 100
    };

    public static RewardEvent LessonCompleted(
        string lessonTitle,
        double accuracyPercent,
        int xpEarned,
        bool isProvisional = false,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.LessonCompleted,
            Title = "Hoàn thành bài học!",
            Subtitle = $"{lessonTitle} • Độ chính xác {Math.Round(accuracyPercent)}%",
            Amount = Math.Max(0, xpEarned),
            IconKey = "lesson_complete",
            Priority = GetDefaultPriority(RewardEventType.LessonCompleted),
            IsProvisional = isProvisional,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    public static RewardEvent XpGained(
        int xpAmount,
        string? subtitle = null,
        bool isProvisional = false,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.XpGained,
            Title = $"+{Math.Max(0, xpAmount)} XP",
            Subtitle = subtitle ?? (isProvisional ? "Tạm tính · Chờ xác nhận" : "Điểm kinh nghiệm mới"),
            Amount = Math.Max(0, xpAmount),
            IconKey = "xp_bolt",
            Priority = GetDefaultPriority(RewardEventType.XpGained),
            MergeKey = "xp_total",
            IsProvisional = isProvisional,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    public static RewardEvent DailyGoalReached(
        int dailyGoalXp,
        bool isProvisional = false,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.DailyGoalReached,
            Title = "Đạt mục tiêu ngày!",
            Subtitle = $"Bạn đã hoàn thành {dailyGoalXp} XP hôm nay",
            Amount = Math.Max(0, dailyGoalXp),
            IconKey = "daily_goal",
            Priority = GetDefaultPriority(RewardEventType.DailyGoalReached),
            MergeKey = $"daily_goal_{DateOnly.FromDateTime((utcNow ?? DateTime.UtcNow).AddHours(7)):yyyyMMdd}",
            IsProvisional = isProvisional,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    public static RewardEvent StreakMilestone(
        int streakDays,
        bool isProvisional = false,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.StreakMilestone,
            Title = $"Chuỗi {streakDays} ngày liên tiếp!",
            Subtitle = streakDays >= 7 ? "Phong độ tuyệt vời, đừng để ngọn lửa tắt nhé!" : "Khởi đầu cực tốt, tiếp tục duy trì!",
            Amount = Math.Max(1, streakDays),
            IconKey = "streak_flame",
            Priority = GetDefaultPriority(RewardEventType.StreakMilestone),
            IsProvisional = isProvisional,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    public static RewardEvent BadgeUnlocked(
        string badgeCode,
        string title,
        string? description = null,
        string? iconKey = null,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.BadgeUnlocked,
            Title = title,
            Subtitle = description ?? "Bạn vừa mở khóa huy hiệu mới!",
            BadgeOrItemCode = badgeCode,
            IconKey = string.IsNullOrWhiteSpace(iconKey) ? "badge_star" : iconKey,
            Priority = GetDefaultPriority(RewardEventType.BadgeUnlocked),
            IsProvisional = false,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    /// <summary>Huân chương có hạng; hạng quyết định màu viền và mức ăn mừng.</summary>
    public static RewardEvent MedalUnlocked(string title, string? subtitle, MedalTier tier) => new()
    {
        Type = RewardEventType.MedalUnlocked,
        Title = title,
        Subtitle = subtitle,
        IconKey = "medal_star",
        Priority = GetDefaultPriority(RewardEventType.MedalUnlocked),
        MetadataJson = tier.ToString()
    };

    public static RewardEvent GiftReceived(
        string title,
        string? subtitle = null,
        string? itemCode = null,
        int quantity = 1,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.GiftReceived,
            Title = title,
            Subtitle = subtitle ?? "Chạm để mở hộp quà của bạn!",
            Amount = Math.Max(1, quantity),
            BadgeOrItemCode = itemCode,
            IconKey = "gift_box",
            Priority = GetDefaultPriority(RewardEventType.GiftReceived),
            IsProvisional = false,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };

    public static RewardEvent ItemReceived(
        string itemCode,
        string itemName,
        int quantity = 1,
        string? iconKey = null,
        DateTime? utcNow = null) => new()
        {
            Type = RewardEventType.ItemReceived,
            Title = itemName,
            Subtitle = quantity > 1 ? $"x{quantity} đã được thêm vào túi đồ" : "Vật phẩm mới đã vào túi đồ",
            Amount = Math.Max(1, quantity),
            BadgeOrItemCode = itemCode,
            IconKey = string.IsNullOrWhiteSpace(iconKey) ? "item_chest" : iconKey,
            Priority = GetDefaultPriority(RewardEventType.ItemReceived),
            MergeKey = $"item_{itemCode}",
            IsProvisional = false,
            CreatedAtUtc = utcNow ?? DateTime.UtcNow
        };
}
