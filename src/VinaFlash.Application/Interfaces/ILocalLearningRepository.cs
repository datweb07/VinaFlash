using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;

namespace VinaFlash.Application.Interfaces;

public sealed record LocalProfileStatsDto(
    int TotalXp,
    int TodayXp,
    int DailyGoalXp,
    int CurrentStreak,
    int LongestStreak,
    string TimeZoneId,
    DateOnly? LastStudyDateLocal,
    int UnsyncedAttemptsCount,
    DateOnly? StreakValidThroughLocal = null);

public sealed record LocalAttemptSaveResult(
    Guid AttemptId,
    int ProvisionalXpAwarded,
    bool IsPassed,
    double AccuracyPercent,
    LocalProfileStatsDto UpdatedStats);

public interface ILocalLearningRepository
{
    Task EnsureSeededAsync(CancellationToken ct = default);
    Task<IReadOnlyList<CourseSummaryDto>> GetCoursesAsync(CancellationToken ct = default);
    Task<CourseDetailDto?> GetCourseDetailAsync(Guid courseId, CancellationToken ct = default);
    Task<LessonDetailDto?> GetLessonDetailAsync(Guid lessonId, CancellationToken ct = default);
    Task SaveCourseBundleAsync(CourseBundleDto bundle, CancellationToken ct = default);
    Task<string?> GetCourseETagAsync(Guid courseId, CancellationToken ct = default);

    Task<LocalAttemptSaveResult> RecordAttemptLocallyAsync(
        Guid lessonId,
        int totalQuestions,
        int correctCount,
        int wrongCount,
        int durationSeconds,
        CancellationToken ct = default, int spokenCount = 0);

    Task<LocalProfileStatsDto> GetProfileStatsAsync(CancellationToken ct = default);
    Task UpdatePreferencesLocallyAsync(int dailyGoalXp, string timeZoneId, CancellationToken ct = default);
    /// <summary>Toàn bộ từ vựng của các bài đã đóng kèm app, để chọn "Từ của ngày".</summary>
    Task<IReadOnlyList<VocabularyItemDto>> GetAllVocabularyAsync(CancellationToken ct = default);
    /// <summary>Những ngày có học (được XP) ghi trên máy này, trong một tháng.</summary>
    Task<IReadOnlyList<DateOnly>> GetStudyDaysAsync(int year, int month, CancellationToken ct = default);
    Task<IReadOnlyList<SyncLessonAttemptDto>> GetUnsyncedAttemptsAsync(CancellationToken ct = default);
    Task MarkAttemptsSyncedAsync(IEnumerable<Guid> attemptIds, CancellationToken ct = default);
    Task ApplyRemoteAttemptsAsync(IEnumerable<SyncLessonAttemptDto> remoteAttempts, CancellationToken ct = default);
    Task ApplyRemoteProfileStatsAsync(SyncUserProfileStatsDto remoteStats, CancellationToken ct = default);

    /// <summary>
    /// Cầu nối từ vựng: thêm các từ mới học trong bài vào bộ thẻ "Từ vựng đã học" để ôn bằng SM-2.
    /// Trả về số thẻ mới được thêm (bỏ qua từ đã có sẵn).
    /// </summary>
    Task<int> AddVocabularyToLearnedDeckAsync(IEnumerable<VocabularyItemDto> vocabulary, CancellationToken ct = default);
}
