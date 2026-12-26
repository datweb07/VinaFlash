using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

public class UserProfileStats : BaseEntity
{
    public const int DefaultDailyGoalXp = 20;
    public const string DefaultTimeZoneId = "Asia/Ho_Chi_Minh";
    public const int DefaultMaxHearts = 5;

    public Guid UserId { get; set; }
    public int TotalXp { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    /// <summary>Người học đã tắt luyện nói thì không giao nhiệm vụ nói.</summary>
    public bool SpeakingDisabled { get; set; }

    public int DailyGoalXp { get; set; } = DefaultDailyGoalXp;
    public string TimeZoneId { get; set; } = DefaultTimeZoneId;
    public DateOnly? LastStudyDateLocal { get; set; }

    // Chuỗi vừa mất, để người có gói sửa lại được trong vài ngày
    public int LostStreak { get; set; }
    /// <summary>Ngày học cuối cùng của chuỗi đã mất.</summary>
    public DateOnly? LostStreakLastDay { get; set; }
    /// <summary>Ngày chuỗi bắt đầu lại từ đầu.</summary>
    public DateOnly? LostStreakOn { get; set; }

    public int HeartsCurrent { get; set; } = DefaultMaxHearts;
}
