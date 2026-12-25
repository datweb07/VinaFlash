using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Exercises;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api")]
public sealed class CoursesController : ControllerBase
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IMemoryCache _cache;

    public CoursesController(AppDbContext db, IDateTimeProvider clock, IMemoryCache cache)
    {
        _db = db;
        _clock = clock;
        _cache = cache;
    }

    [HttpGet("courses")]
    [ProducesResponseType(typeof(IReadOnlyList<CourseSummaryDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCourses(CancellationToken ct)
    {
        var userId = User.GetUserId();

        var courses = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Status == ContentStatus.Published)
            .OrderBy(c => c.SortOrder)
            .Select(c => new
            {
                c.Id,
                c.Slug,
                c.Title,
                c.Description,
                c.Level,
                c.SortOrder,
                c.CoverImageUrl,
                c.UpdatedAt,
                PublishedUnits = c.Units
                    .Where(u => u.Status == ContentStatus.Published)
                    .Select(u => new
                    {
                        u.Id,
                        LessonIds = u.Lessons
                            .Where(l => l.Status == ContentStatus.Published)
                            .Select(l => l.Id)
                            .ToList()
                    })
                    .ToList()
            })
            .ToListAsync(ct);

        var completedLessonIds = (await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .ToListAsync(ct)).ToHashSet();

        var result = courses.Select(c =>
        {
            var allLessonIds = c.PublishedUnits.SelectMany(u => u.LessonIds).ToList();
            int completedCount = allLessonIds.Count(id => completedLessonIds.Contains(id));
            return new CourseSummaryDto(
                c.Id, c.Slug, c.Title, c.Description, c.Level, c.SortOrder, c.CoverImageUrl,
                TotalUnits: c.PublishedUnits.Count,
                TotalLessons: allLessonIds.Count,
                CompletedLessons: completedCount,
                UpdatedAt: c.UpdatedAt);
        }).ToList();

        return Ok(result);
    }

    [HttpGet("courses/{courseId:guid}")]
    [ProducesResponseType(typeof(CourseDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCourseDetail(Guid courseId, CancellationToken ct)
    {
        var userId = User.GetUserId();

        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId && c.Status == ContentStatus.Published)
            .Include(c => c.Units.Where(u => u.Status == ContentStatus.Published).OrderBy(u => u.SortOrder))
                .ThenInclude(u => u.Lessons.Where(l => l.Status == ContentStatus.Published).OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.Exercises)
            .FirstOrDefaultAsync(ct);

        if (course is null)
        {
            return NotFound();
        }

        var userAttempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .Select(a => new { a.LessonId, a.IsPassed, a.TotalQuestions, a.CorrectCount })
            .ToListAsync(ct);

        var bestByLesson = userAttempts
            .GroupBy(a => a.LessonId)
            .ToDictionary(
                g => g.Key,
                g => (
                    IsPassed: g.Any(x => x.IsPassed),
                    BestScore: g.Max(x => x.TotalQuestions > 0 ? (int)Math.Round(100.0 * x.CorrectCount / x.TotalQuestions) : 0)
                ));

        var skipped = (await _db.PlacementSkips.AsNoTracking()
            .Where(s => s.UserId == userId)
            .Select(s => s.LessonId)
            .ToListAsync(ct)).ToHashSet();

        // Bài đầu tiên luôn mở; các bài sau mở khi bài liền trước đã xong hoặc được bỏ qua nhờ kiểm tra đầu vào
        bool previousCompleted = true;
        var unitDtos = new List<UnitDto>();

        foreach (var unit in course.Units.OrderBy(u => u.SortOrder))
        {
            var lessonDtos = new List<LessonSummaryDto>();
            foreach (var lesson in unit.Lessons.OrderBy(l => l.SortOrder))
            {
                bestByLesson.TryGetValue(lesson.Id, out var stat);
                bool isCompleted = stat.IsPassed;
                bool isSkipped = !isCompleted && skipped.Contains(lesson.Id);
                bool isUnlocked = previousCompleted || isCompleted || isSkipped;

                lessonDtos.Add(new LessonSummaryDto(
                    lesson.Id,
                    lesson.UnitId,
                    lesson.Title,
                    lesson.Description,
                    lesson.SortOrder,
                    lesson.XpReward,
                    lesson.Exercises.Count,
                    IsCompleted: isCompleted,
                    IsUnlocked: isUnlocked,
                    BestScorePercent: stat.BestScore,
                    UpdatedAt: lesson.UpdatedAt,
                    IsSkipped: isSkipped));

                previousCompleted = isCompleted || isSkipped;
            }

            unitDtos.Add(new UnitDto(
                unit.Id,
                unit.CourseId,
                unit.Title,
                unit.Description,
                unit.SortOrder,
                lessonDtos,
                unit.UpdatedAt));
        }

        return Ok(new CourseDetailDto(
            course.Id,
            course.Slug,
            course.Title,
            course.Description,
            course.Level,
            course.SortOrder,
            course.CoverImageUrl,
            unitDtos,
            course.UpdatedAt));
    }

    [HttpGet("lessons/{lessonId:guid}")]
    [ProducesResponseType(typeof(LessonDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetLessonDetail(Guid lessonId, CancellationToken ct)
    {
        var cacheKey = $"lesson_detail_{lessonId}";
        var cached = await _cache.GetOrCreateAsync(cacheKey, async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(2);

            var lesson = await _db.Lessons
                .AsNoTracking()
                .Where(l =>
                    l.Id == lessonId &&
                    l.Status == ContentStatus.Published &&
                    l.Unit != null && l.Unit.Status == ContentStatus.Published &&
                    l.Unit.Course != null && l.Unit.Course.Status == ContentStatus.Published)
                .Include(l => l.Exercises.OrderBy(e => e.SortOrder))
                .FirstOrDefaultAsync(ct);

            if (lesson is null)
            {
                return null;
            }

            var vocab = string.IsNullOrWhiteSpace(lesson.VocabularyJson)
                ? new List<VocabularyItemDto>()
                : JsonSerializer.Deserialize<List<VocabularyItemDto>>(lesson.VocabularyJson, JsonOptions) ?? new List<VocabularyItemDto>();

            var exercises = lesson.Exercises
                .OrderBy(e => e.SortOrder)
                .Select(e => new ExerciseDto(
                    e.Id, e.LessonId, e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson, e.UpdatedAt))
                .ToList();

            var dto = new LessonDetailDto(
                lesson.Id, lesson.UnitId, lesson.Title, lesson.Description,
                lesson.SortOrder, lesson.XpReward, vocab, exercises, lesson.UpdatedAt);

            var latestTicks = Math.Max(
                lesson.UpdatedAt.Ticks,
                exercises.Count > 0 ? exercises.Max(e => e.UpdatedAt.Ticks) : 0);
            var etag = ComputeETag($"lesson:{lesson.Id}:{latestTicks}:{exercises.Count}");

            return new CachedLessonResponse(dto, etag);
        });

        if (cached is null)
        {
            return NotFound();
        }

        if (Request.Headers.IfNoneMatch.Any(v => string.Equals(v, cached.ETag, StringComparison.Ordinal)))
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        Response.Headers.ETag = cached.ETag;
        return Ok(cached.Dto);
    }

    /// <summary>
    /// Tải gói nội dung offline cho 1 khóa học (hỗ trợ updatedSince và ETag để mobile cache SQLite).
    /// </summary>
    [HttpGet("courses/{courseId:guid}/bundle")]
    [ProducesResponseType(typeof(CourseBundleDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status304NotModified)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCourseBundle(
        Guid courseId,
        [FromQuery] DateTime? updatedSince,
        CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId && c.Status == ContentStatus.Published)
            .Include(c => c.Units.Where(u => u.Status == ContentStatus.Published).OrderBy(u => u.SortOrder))
                .ThenInclude(u => u.Lessons.Where(l => l.Status == ContentStatus.Published).OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.Exercises.OrderBy(e => e.SortOrder))
            .FirstOrDefaultAsync(ct);

        if (course is null)
        {
            return NotFound();
        }

        DateTime maxUpdated = course.UpdatedAt;
        foreach (var u in course.Units)
        {
            if (u.UpdatedAt > maxUpdated) maxUpdated = u.UpdatedAt;
            foreach (var l in u.Lessons)
            {
                if (l.UpdatedAt > maxUpdated) maxUpdated = l.UpdatedAt;
                foreach (var e in l.Exercises)
                {
                    if (e.UpdatedAt > maxUpdated) maxUpdated = e.UpdatedAt;
                }
            }
        }

        var etag = ComputeETag($"bundle:{course.Id}:{maxUpdated.Ticks}");
        Response.Headers.ETag = etag;

        if (Request.Headers.IfNoneMatch.Any(v => string.Equals(v, etag, StringComparison.Ordinal)))
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        if (updatedSince.HasValue && maxUpdated <= updatedSince.Value.ToUniversalTime())
        {
            return StatusCode(StatusCodes.Status304NotModified);
        }

        var unitBundles = course.Units
            .OrderBy(u => u.SortOrder)
            .Select(u => new UnitBundleDto(
                u.Id, u.Title, u.Description, u.SortOrder, u.UpdatedAt,
                u.Lessons.OrderBy(l => l.SortOrder).Select(l => new LessonBundleDto(
                    l.Id, l.Title, l.Description, l.SortOrder, l.XpReward, l.VocabularyJson, l.UpdatedAt,
                    l.Exercises.OrderBy(e => e.SortOrder).Select(e => new ExerciseDto(
                        e.Id, e.LessonId, e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson, e.UpdatedAt)).ToList()
                )).ToList()
            )).ToList();

        return Ok(new CourseBundleDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level,
            _clock.UtcNow, etag, unitBundles));
    }

    /// <summary>
    /// Bài kiểm tra xếp lớp ngắn (6 câu từ các chương khác nhau) giúp người học chọn điểm bắt đầu.
    /// </summary>
    [HttpGet("placement-test")]
    [ProducesResponseType(typeof(PlacementTestDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetPlacementTest(CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Where(c => c.Status == ContentStatus.Published)
            .OrderBy(c => c.SortOrder)
            .Include(c => c.Units.Where(u => u.Status == ContentStatus.Published).OrderBy(u => u.SortOrder))
                .ThenInclude(u => u.Lessons.Where(l => l.Status == ContentStatus.Published).OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.Exercises.OrderBy(e => e.SortOrder))
            .FirstOrDefaultAsync(ct);

        if (course is null) return NotFound();

        // Chọn tối đa 1 câu tiêu biểu (MultipleChoice/FillBlank/Translate) cho mỗi bài học (tối đa 6 câu)
        var picked = new List<ExerciseDto>();
        foreach (var unit in course.Units.OrderBy(u => u.SortOrder))
        {
            foreach (var lesson in unit.Lessons.OrderBy(l => l.SortOrder))
            {
                var ex = lesson.Exercises
                    .FirstOrDefault(e => e.Type is ExerciseType.MultipleChoice or ExerciseType.FillBlank or ExerciseType.TranslateEnToVi)
                    ?? lesson.Exercises.FirstOrDefault();

                if (ex is not null)
                {
                    picked.Add(new ExerciseDto(
                        ex.Id, ex.LessonId, ex.Type, picked.Count + 1,
                        ex.Prompt, ex.Explanation, ex.PayloadJson, ex.UpdatedAt));
                }

                if (picked.Count >= 6) break;
            }

            if (picked.Count >= 6) break;
        }

        return Ok(new PlacementTestDto(course.Id, course.Title, picked));
    }

    private static string ComputeETag(string seed)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        return $"\"{Convert.ToHexString(hash)[..16]}\"";
    }

    private sealed record CachedLessonResponse(LessonDetailDto Dto, string ETag);
}
