using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.DTOs;

public sealed record SubmitLessonAttemptRequest(
    Guid AttemptId,
    Guid LessonId,
    int TotalQuestions,
    int CorrectCount,
    int WrongCount,
    int DurationSeconds,
    DateTime? CompletedAtUtc = null,
    int SpokenCount = 0,
    int EnergyWon = 0,
    IReadOnlyList<Guid>? MissedExerciseIds = null);

public sealed record LessonAttemptResultDto(
    Guid AttemptId,
    Guid LessonId,
    bool IsDuplicate,
    bool IsPassed,
    double AccuracyPercent,
    int XpAwarded,
    bool HitDailyLessonCap,
    int TotalXp,
    int TodayXp,
    int DailyGoalXp,
    int CurrentStreak,
    int LongestStreak,
    IReadOnlyList<UnlockedAchievementDto> NewlyUnlockedAchievements,
    int CoinsAwarded = 0,
    int GemsAwarded = 0,
    bool StreakFreezeUsed = false,
    int EventCurrencyGained = 0,
    string? EventCurrencyName = null,
    int EnergyAwarded = 0);

public sealed record UnlockedAchievementDto(
    Guid AchievementId,
    string Code,
    string Title,
    string Description,
    string IconName,
    DateTime UnlockedAt);

public sealed record AchievementProgressDto(
    Guid Id,
    string Code,
    string Title,
    string Description,
    string IconName,
    AchievementRuleType RuleType,
    int Threshold,
    int CurrentValue,
    bool IsUnlocked,
    DateTime? UnlockedAt);

public sealed record UserProgressSummaryDto(
    int TotalXp,
    int TodayXp,
    int DailyGoalXp,
    int CurrentStreak,
    int LongestStreak,
    string TimeZoneId,
    DateOnly? LastStudyDateLocal,
    int CompletedLessonsCount,
    int TotalAttemptsCount,
    bool HeartsEnabled,
    int HeartsCurrent,
    IReadOnlyList<DailyQuestDto> DailyQuests);

public sealed record DailyQuestDto(
    string Code,
    string Title,
    int Current,
    int Target,
    bool IsCompleted);

public sealed record UpdateLearningPreferencesRequest(
    int DailyGoalXp,
    string TimeZoneId,
    bool? SpeakingEnabled = null);

public sealed record LeaderboardEntryDto(
    int Rank,
    Guid UserId,
    string DisplayName,
    int WeeklyXp,
    int CurrentStreak,
    bool IsCurrentUser);

public sealed record WeeklyLeaderboardDto(
    DateOnly WeekStartLocal,
    DateOnly WeekEndLocal,
    IReadOnlyList<LeaderboardEntryDto> TopEntries,
    LeaderboardEntryDto? CurrentUserEntry);

public sealed record PlacementTestDto(
    Guid CourseId,
    string CourseTitle,
    IReadOnlyList<ExerciseDto> Questions);

public sealed record SubmitPlacementRequest(
    Guid CourseId,
    int TotalQuestions,
    int CorrectCount,
    bool SkipAhead = true);

/// <summary>Đạt bao nhiêu thì được bỏ qua mấy bài đầu: máy và máy chủ dùng chung một luật.</summary>
public static class PlacementPolicy
{
    public static int LessonsToSkip(int totalQuestions, int correctCount) =>
        totalQuestions <= 0 ? 0 : ((double)Math.Clamp(correctCount, 0, totalQuestions) / totalQuestions) switch
        {
            >= 0.8 => 3, // cả chương 1
            >= 0.5 => 1,
            _ => 0
        };
}

public sealed record PlacementResultDto(
    string RecommendedLevel,
    int UnlockedLessonsCount,
    string Message);
