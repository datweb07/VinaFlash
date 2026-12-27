using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.DTOs;

// ==================== ADMIN USERS ====================

public sealed record AdminUserListItemDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsLocked,
    int TotalXp,
    int CurrentStreak,
    DateTime CreatedAt,
    DateTime? LastActiveAt);

public sealed record AdminUserRecentAttemptDto(
    Guid Id,
    Guid LessonId,
    string LessonTitle,
    int CorrectCount,
    int TotalQuestions,
    int XpAwarded,
    bool IsPassed,
    DateTime CompletedAt);

public sealed record AdminUserDetailDto(
    Guid Id,
    string Email,
    string DisplayName,
    IReadOnlyList<string> Roles,
    bool IsLocked,
    DateTime CreatedAt,
    DateTime? LastActiveAt,
    int TotalXp,
    int CurrentStreak,
    int LongestStreak,
    int DailyGoalXp,
    string TimeZoneId,
    int CompletedLessonsCount,
    int TotalDecksCount,
    int TotalCardsCount,
    int TotalReviewsCount,
    IReadOnlyList<AdminUserRecentAttemptDto> RecentAttempts);

public sealed record UpdateUserRoleRequest(string Role, string? Reason = null);

// ==================== ADMIN CONTENT ====================

public sealed record AdminCourseListItemDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string Level,
    ContentStatus Status,
    int SortOrder,
    string? CoverImageUrl,
    int UnitCount,
    int LessonCount,
    DateTime UpdatedAt);

public sealed record AdminCourseTreeDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string Level,
    ContentStatus Status,
    int SortOrder,
    string? CoverImageUrl,
    DateTime UpdatedAt,
    IReadOnlyList<AdminUnitNodeDto> Units);

public sealed record AdminUnitNodeDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string? Description,
    ContentStatus Status,
    int SortOrder,
    DateTime UpdatedAt,
    IReadOnlyList<AdminLessonNodeDto> Lessons);

public sealed record AdminLessonNodeDto(
    Guid Id,
    Guid UnitId,
    string Title,
    string? Description,
    ContentStatus Status,
    int SortOrder,
    int XpReward,
    string? VocabularyJson,
    DateTime UpdatedAt,
    IReadOnlyList<ExerciseDto> Exercises);

public sealed record UpsertCourseRequest(
    string Slug,
    string Title,
    string? Description,
    string Level,
    int SortOrder,
    string? CoverImageUrl = null);

public sealed record UpsertUnitRequest(
    Guid CourseId,
    string Title,
    string? Description,
    int SortOrder);

public sealed record UpsertLessonRequest(
    Guid UnitId,
    string Title,
    string? Description,
    int SortOrder,
    int XpReward = 20,
    string? VocabularyJson = null);

public sealed record UpsertExerciseRequest(
    Guid LessonId,
    ExerciseType Type,
    int SortOrder,
    string Prompt,
    string? Explanation,
    string PayloadJson);

public sealed record ReorderItemDto(Guid Id, int SortOrder);

public sealed record ReorderContentRequest(
    string EntityType,
    IReadOnlyList<ReorderItemDto> Items);

public sealed record CourseImportExportDto(
    string Slug,
    string Title,
    string? Description,
    string Level,
    int SortOrder,
    string? CoverImageUrl,
    IReadOnlyList<UnitImportExportDto> Units);

public sealed record UnitImportExportDto(
    string Title,
    string? Description,
    int SortOrder,
    IReadOnlyList<LessonImportExportDto> Lessons);

public sealed record LessonImportExportDto(
    string Title,
    string? Description,
    int SortOrder,
    int XpReward,
    string? VocabularyJson,
    IReadOnlyList<ExerciseImportExportDto> Exercises);

public sealed record ExerciseImportExportDto(
    ExerciseType Type,
    int SortOrder,
    string Prompt,
    string? Explanation,
    string PayloadJson);

// ==================== ADMIN MEDIA ====================

public sealed record PresignMediaRequest(
    string FileName,
    string ContentType,
    long SizeBytes);

public sealed record PresignMediaResponse(
    Guid AssetId,
    string StorageKey,
    string UploadUrl,
    string PublicUrl,
    string UploadMethod,
    DateTime ExpiresAtUtc,
    string StorageProvider);

public sealed record MediaAssetDto(
    Guid Id,
    string StorageKey,
    string Url,
    string ContentType,
    long SizeBytes,
    Guid UploadedByUserId,
    DateTime CreatedAt);

// ==================== ADMIN ANALYTICS ====================

public sealed record DailyMetricPointDto(
    DateOnly Date,
    int ActiveUsers,
    int NewUsers,
    int LessonsCompleted,
    int XpEarned);

public sealed record WeeklyRetentionPointDto(
    DateOnly CohortWeekStart,
    int CohortSize,
    int RetainedWeek1Count,
    double RetainedWeek1Percent);

public sealed record AnalyticsOverviewDto(
    DateOnly FromDate,
    DateOnly ToDate,
    int TotalUsers,
    int NewUsersInRange,
    int Dau,
    int Wau,
    int Mau,
    int TotalLessonsCompletedInRange,
    int TotalXpInRange,
    IReadOnlyList<DailyMetricPointDto> DailySeries,
    IReadOnlyList<WeeklyRetentionPointDto> WeeklyRetention);

public sealed record HardLessonStatDto(
    Guid LessonId,
    string LessonTitle,
    string UnitTitle,
    int TotalAttempts,
    double AverageAccuracyPercent,
    double FailRatePercent);

// ==================== ADMIN SYSTEM ====================

public sealed record AdminAchievementDto(
    Guid Id,
    string Code,
    string Title,
    string Description,
    string IconName,
    AchievementRuleType RuleType,
    int Threshold,
    bool IsActive,
    int UnlockedUsersCount);

public sealed record UpsertAchievementRequest(
    string Code,
    string Title,
    string Description,
    string IconName,
    AchievementRuleType RuleType,
    int Threshold,
    bool IsActive = true);

public sealed record AppSettingDto(
    string Key,
    string ValueJson,
    string? Description,
    DateTime UpdatedAt);

public sealed record UpdateAppSettingRequest(
    string ValueJson,
    string? Description = null,
    string? Reason = null,
    DateTime? UpdatedAtUtc = null);

public sealed record AuditLogDto(
    Guid Id,
    Guid ActorUserId,
    string? ActorEmail,
    string Action,
    string EntityType,
    string? EntityId,
    string? MetadataJson,
    string? IpAddress,
    DateTime CreatedAt);
