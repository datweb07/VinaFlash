namespace VinaFlash.Domain.Enums;

/// <summary>
/// Luật mở khóa thành tích / nhiệm vụ.
/// QUY ƯỚC BẮT BUỘC: Chỉ thêm giá trị mới ở cuối enum, tuyệt đối không đổi số của giá trị cũ (0..4).
/// </summary>
public enum AchievementRuleType
{
    LessonsCompleted = 0,
    TotalXp = 1,
    StreakDays = 2,
    PerfectLessons = 3,
    CardsReviewed = 4,

    // Mở rộng Giai đoạn 6 (Thành tích 2.0 & Nhiệm vụ)
    ConsecutivePerfectLessons = 5,
    SpeakingExercisesCompleted = 6,
    PracticeSessionsCompleted = 7,
    FriendsCount = 8,
    EventsParticipated = 9
}
