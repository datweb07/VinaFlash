using VinaFlash.Application.Exercises;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.DTOs;

public sealed record CourseSummaryDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string Level,
    int SortOrder,
    string? CoverImageUrl,
    int TotalUnits,
    int TotalLessons,
    int CompletedLessons,
    DateTime UpdatedAt);

public sealed record CourseDetailDto(
    Guid Id,
    string Slug,
    string Title,
    string? Description,
    string Level,
    int SortOrder,
    string? CoverImageUrl,
    IReadOnlyList<UnitDto> Units,
    DateTime UpdatedAt);

public sealed record UnitDto(
    Guid Id,
    Guid CourseId,
    string Title,
    string? Description,
    int SortOrder,
    IReadOnlyList<LessonSummaryDto> Lessons,
    DateTime UpdatedAt);

public sealed record LessonSummaryDto(
    Guid Id,
    Guid UnitId,
    string Title,
    string? Description,
    int SortOrder,
    int XpReward,
    int ExerciseCount,
    bool IsCompleted,
    bool IsUnlocked,
    int BestScorePercent,
    DateTime UpdatedAt,
    bool IsSkipped = false);

public sealed record LessonDetailDto(
    Guid Id,
    Guid UnitId,
    string Title,
    string? Description,
    int SortOrder,
    int XpReward,
    IReadOnlyList<VocabularyItemDto> Vocabulary,
    IReadOnlyList<ExerciseDto> Exercises,
    DateTime UpdatedAt);

public sealed record ExerciseDto(
    Guid Id,
    Guid LessonId,
    ExerciseType Type,
    int SortOrder,
    string Prompt,
    string? Explanation,
    string PayloadJson,
    DateTime UpdatedAt);

/// <summary>
/// Gói dữ liệu offline cho 1 khóa học (hỗ trợ updatedSince và ETag).
/// </summary>
public sealed record CourseBundleDto(
    Guid CourseId,
    string Slug,
    string Title,
    string? Description,
    string Level,
    DateTime ServerTimestampUtc,
    string ETag,
    IReadOnlyList<UnitBundleDto> Units);

public sealed record UnitBundleDto(
    Guid Id,
    string Title,
    string? Description,
    int SortOrder,
    DateTime UpdatedAt,
    IReadOnlyList<LessonBundleDto> Lessons);

public sealed record LessonBundleDto(
    Guid Id,
    string Title,
    string? Description,
    int SortOrder,
    int XpReward,
    string? VocabularyJson,
    DateTime UpdatedAt,
    IReadOnlyList<ExerciseDto> Exercises);
