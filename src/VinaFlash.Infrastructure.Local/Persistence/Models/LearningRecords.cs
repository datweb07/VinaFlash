using SQLite;

namespace VinaFlash.Infrastructure.Local.Persistence.Models;

[Table("Courses")]
public sealed class CourseRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Level { get; set; } = "Beginner";
    public int SortOrder { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? CachedETag { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("Units")]
public sealed class UnitRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid CourseId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("Lessons")]
public sealed class LessonRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid UnitId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public int SortOrder { get; set; }
    public int XpReward { get; set; } = 20;
    public string? VocabularyJson { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("Exercises")]
public sealed class ExerciseRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid LessonId { get; set; }
    public int Type { get; set; }
    public int SortOrder { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string? Explanation { get; set; }
    public string PayloadJson { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
}

[Table("LessonAttempts")]
public sealed class LessonAttemptRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }
    [Indexed]
    public Guid LessonId { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int DurationSeconds { get; set; }
    public int SpokenCount { get; set; }
    public int EnergyWon { get; set; }
    /// <summary>Mã các câu trả lời sai ở lượt đầu, cách nhau bằng dấu phẩy. Máy chủ ghi chúng vào Sổ lỗi sai.</summary>
    public string? MissedExerciseIds { get; set; }
    public int XpAwarded { get; set; }
    public bool IsPassed { get; set; }
    public bool IsSynced { get; set; }
    public DateTime CompletedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
}

/// <summary>Bài được mở sẵn nhờ kiểm tra đầu vào, chưa hề học.</summary>
[Table("PlacementSkips")]
public sealed class PlacementSkipRecord
{
    [PrimaryKey]
    public Guid LessonId { get; set; }
}

[Table("UserProfileStats")]
public sealed class UserProfileStatsRecord
{
    [PrimaryKey]
    public int SingletonId { get; set; } = 1;
    public int TotalXp { get; set; }
    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }
    public int DailyGoalXp { get; set; } = 20;
    /// <summary>Mục tiêu vừa chọn trên máy, chưa gửi lên máy chủ: đồng bộ không được ghi đè.</summary>
    public bool IsGoalPending { get; set; }
    /// <summary>Kết quả xếp lớp làm lúc còn là khách, chờ gửi lên khi đăng nhập.</summary>
    public string? PendingPlacementCourseId { get; set; }
    public int PendingPlacementTotal { get; set; }
    public int PendingPlacementCorrect { get; set; }
    public bool PendingPlacementRestart { get; set; }
    public string TimeZoneId { get; set; } = "Asia/Ho_Chi_Minh";
    public string? LastStudyDateLocalIso { get; set; }
    /// <summary>Số khiên giữ chuỗi theo lần đồng bộ gần nhất.</summary>
    public int StreakFreezes { get; set; }
    public int TodayXp { get; set; }
    public string? TodayDateLocalIso { get; set; }
    public DateTime UpdatedAt { get; set; }
}
