using VinaFlash.Application.Economy;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.DTOs;

public record SyncDeckDto(
    Guid Id,
    string Name,
    string? Description,
    int DailyNewCardLimit,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncCardDto(
    Guid Id,
    Guid DeckId,
    string FrontText,
    string BackText,
    string? Phonetic,
    string? ExampleSentence,
    string? Notes,
    int RepetitionCount,
    int IntervalDays,
    double EaseFactor,
    DateTime? NextReviewAt,
    DateTime? LastReviewedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncReviewLogDto(
    Guid Id,
    Guid CardId,
    ReviewRating Rating,
    int PreviousIntervalDays,
    int NewIntervalDays,
    double NewEaseFactor,
    DateTime ReviewedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncLessonAttemptDto(
    Guid Id,
    Guid LessonId,
    int TotalQuestions,
    int CorrectCount,
    int WrongCount,
    int DurationSeconds,
    int XpAwarded,
    bool IsPassed,
    DateTime CompletedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted,
    int SpokenCount = 0,
    string Source = LessonAttemptSource.Lesson,
    int EnergyWon = 0,
    IReadOnlyList<Guid>? MissedExerciseIds = null);

/// <summary>Nguồn gốc của một dòng đồng bộ. App cũ không đọc trường này và coi bài được bỏ qua là đã đạt, như trước.</summary>
public static class LessonAttemptSource
{
    public const string Lesson = "Lesson";
    public const string Placement = "Placement";
}

public record SyncUserProfileStatsDto(
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int DailyGoalXp,
    string TimeZoneId,
    DateOnly? LastStudyDateLocal,
    int HeartsCurrent,
    DateTime UpdatedAt,
    int StreakFreezeCount = 0);

public record SyncPullResponse(
    DateTime ServerTimestampUtc,
    IReadOnlyList<SyncDeckDto> Decks,
    IReadOnlyList<SyncCardDto> Cards,
    IReadOnlyList<SyncReviewLogDto> ReviewLogs,
    IReadOnlyList<SyncLessonAttemptDto>? LessonAttempts = null,
    SyncUserProfileStatsDto? ProfileStats = null,
    WalletDto? Wallet = null);

public record SyncPushRequest(
    IReadOnlyList<SyncDeckDto> Decks,
    IReadOnlyList<SyncCardDto> Cards,
    IReadOnlyList<SyncReviewLogDto> ReviewLogs,
    IReadOnlyList<SyncLessonAttemptDto>? LessonAttempts = null);

public record SyncPushResponse(
    DateTime ServerTimestampUtc,
    int DecksUpserted,
    int CardsUpserted,
    int ReviewLogsInserted,
    int ConflictsResolvedByServer,
    int LessonAttemptsInserted = 0,
    IReadOnlyList<Guid>? RejectedAttemptIds = null);

public record SyncSummaryDto(
    bool IsSuccess,
    string Message,
    DateTime? SyncedAtUtc,
    int PushedDecks = 0,
    int PushedCards = 0,
    int PushedLogs = 0,
    int PulledDecks = 0,
    int PulledCards = 0,
    int PulledLogs = 0,
    int ConflictsResolved = 0);
