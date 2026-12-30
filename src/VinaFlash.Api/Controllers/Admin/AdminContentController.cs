using VinaFlash.Application.Exercises;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Validators;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin")]
public sealed class AdminContentController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IValidator<UpsertCourseRequest> _courseValidator;
    private readonly IValidator<UpsertUnitRequest> _unitValidator;
    private readonly IValidator<UpsertLessonRequest> _lessonValidator;
    private readonly IValidator<UpsertExerciseRequest> _exerciseValidator;
    private readonly IValidator<ReorderContentRequest> _reorderValidator;

    public AdminContentController(
        AppDbContext db,
        IDateTimeProvider clock,
        IAuditLogService audit,
        IValidator<UpsertCourseRequest> courseValidator,
        IValidator<UpsertUnitRequest> unitValidator,
        IValidator<UpsertLessonRequest> lessonValidator,
        IValidator<UpsertExerciseRequest> exerciseValidator,
        IValidator<ReorderContentRequest> reorderValidator)
    {
        _db = db;
        _clock = clock;
        _audit = audit;
        _courseValidator = courseValidator;
        _unitValidator = unitValidator;
        _lessonValidator = lessonValidator;
        _exerciseValidator = exerciseValidator;
        _reorderValidator = reorderValidator;
    }

    // ==================== COURSES ====================

    [HttpGet("courses")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminCourseListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetCourses(CancellationToken ct)
    {
        var courses = await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.SortOrder)
            .Select(c => new AdminCourseListItemDto(
                c.Id, c.Slug, c.Title, c.Description, c.Level, c.Status, c.SortOrder, c.CoverImageUrl,
                c.Units.Count,
                c.Units.SelectMany(u => u.Lessons).Count(),
                c.UpdatedAt))
            .ToListAsync(ct);

        return Ok(courses);
    }

    [HttpGet("courses/{id:guid}/tree")]
    [ProducesResponseType(typeof(AdminCourseTreeDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetCourseTree(Guid id, CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Units.OrderBy(u => u.SortOrder))
                .ThenInclude(u => u.Lessons.OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.Exercises.OrderBy(e => e.SortOrder))
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (course is null) return NotFound();

        var tree = new AdminCourseTreeDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level,
            course.Status, course.SortOrder, course.CoverImageUrl, course.UpdatedAt,
            course.Units.OrderBy(u => u.SortOrder).Select(u => new AdminUnitNodeDto(
                u.Id, u.CourseId, u.Title, u.Description, u.Status, u.SortOrder, u.UpdatedAt,
                u.Lessons.OrderBy(l => l.SortOrder).Select(l => new AdminLessonNodeDto(
                    l.Id, l.UnitId, l.Title, l.Description, l.Status, l.SortOrder, l.XpReward, l.VocabularyJson, l.UpdatedAt,
                    l.Exercises.OrderBy(e => e.SortOrder).Select(e => new ExerciseDto(
                        e.Id, e.LessonId, e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson, e.UpdatedAt)).ToList()
                )).ToList()
            )).ToList());

        return Ok(tree);
    }

    [HttpPost("courses")]
    [ProducesResponseType(typeof(AdminCourseListItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public async Task<IActionResult> CreateCourse([FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var validation = await _courseValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await _db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug, ct))
        {
            return Problem(title: "SLUG_EXISTS", detail: $"Slug '{slug}' đã tồn tại.", statusCode: StatusCodes.Status409Conflict);
        }

        var now = _clock.UtcNow;
        var course = new Course
        {
            Slug = slug,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            Level = request.Level.Trim(),
            SortOrder = request.SortOrder,
            CoverImageUrl = request.CoverImageUrl?.Trim(),
            Status = ContentStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "COURSE_CREATE", "Course", course.Id.ToString(), new { course.Slug, course.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new AdminCourseListItemDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level, course.Status, course.SortOrder, course.CoverImageUrl, 0, 0, course.UpdatedAt));
    }

    [HttpPut("courses/{id:guid}")]
    [ProducesResponseType(typeof(AdminCourseListItemDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateCourse(Guid id, [FromBody] UpsertCourseRequest request, CancellationToken ct)
    {
        var validation = await _courseValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (course is null) return NotFound();

        var slug = request.Slug.Trim().ToLowerInvariant();
        if (await _db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug && c.Id != id, ct))
        {
            return Problem(title: "SLUG_EXISTS", detail: $"Slug '{slug}' đã tồn tại.", statusCode: StatusCodes.Status409Conflict);
        }

        course.Slug = slug;
        course.Title = request.Title.Trim();
        course.Description = request.Description?.Trim();
        course.Level = request.Level.Trim();
        course.SortOrder = request.SortOrder;
        course.CoverImageUrl = request.CoverImageUrl?.Trim();
        course.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "COURSE_UPDATE", "Course", course.Id.ToString(), new { course.Slug, course.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new AdminCourseListItemDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level, course.Status, course.SortOrder, course.CoverImageUrl, 0, 0, course.UpdatedAt));
    }

    [HttpDelete("courses/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DeleteCourse(Guid id, CancellationToken ct)
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == id, ct);
        if (course is null) return NotFound();

        course.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "COURSE_DELETE", "Course", id.ToString(), new { course.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== UNITS ====================

    [HttpPost("units")]
    [ProducesResponseType(typeof(AdminUnitNodeDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateUnit([FromBody] UpsertUnitRequest request, CancellationToken ct)
    {
        var validation = await _unitValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        if (!await _db.Courses.AnyAsync(c => c.Id == request.CourseId, ct))
            return Problem(title: "PARENT_NOT_FOUND", detail: "Khóa học này không còn nữa. Bạn tải lại trang nhé.", statusCode: StatusCodes.Status404NotFound);

        var now = _clock.UtcNow;
        var unit = new Unit
        {
            CourseId = request.CourseId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            SortOrder = request.SortOrder,
            Status = ContentStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Units.Add(unit);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "UNIT_CREATE", "Unit", unit.Id.ToString(), new { unit.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new AdminUnitNodeDto(
            unit.Id, unit.CourseId, unit.Title, unit.Description, unit.Status, unit.SortOrder, unit.UpdatedAt, []));
    }

    [HttpPut("units/{id:guid}")]
    [ProducesResponseType(typeof(AdminUnitNodeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateUnit(Guid id, [FromBody] UpsertUnitRequest request, CancellationToken ct)
    {
        var validation = await _unitValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var unit = await _db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null) return NotFound();

        unit.Title = request.Title.Trim();
        unit.Description = request.Description?.Trim();
        unit.SortOrder = request.SortOrder;
        unit.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "UNIT_UPDATE", "Unit", unit.Id.ToString(), new { unit.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new AdminUnitNodeDto(
            unit.Id, unit.CourseId, unit.Title, unit.Description, unit.Status, unit.SortOrder, unit.UpdatedAt, []));
    }

    [HttpDelete("units/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteUnit(Guid id, CancellationToken ct)
    {
        var unit = await _db.Units.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (unit is null) return NotFound();

        unit.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "UNIT_DELETE", "Unit", id.ToString(), new { unit.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== LESSONS ====================

    [HttpPost("lessons")]
    [ProducesResponseType(typeof(AdminLessonNodeDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateLesson([FromBody] UpsertLessonRequest request, CancellationToken ct)
    {
        var validation = await _lessonValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        if (!await _db.Units.AnyAsync(u => u.Id == request.UnitId, ct))
            return Problem(title: "PARENT_NOT_FOUND", detail: "Chương này không còn nữa. Bạn tải lại trang nhé.", statusCode: StatusCodes.Status404NotFound);

        var now = _clock.UtcNow;
        var lesson = new Lesson
        {
            UnitId = request.UnitId,
            Title = request.Title.Trim(),
            Description = request.Description?.Trim(),
            SortOrder = request.SortOrder,
            XpReward = request.XpReward,
            VocabularyJson = request.VocabularyJson,
            Status = ContentStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Lessons.Add(lesson);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "LESSON_CREATE", "Lesson", lesson.Id.ToString(), new { lesson.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new AdminLessonNodeDto(
            lesson.Id, lesson.UnitId, lesson.Title, lesson.Description, lesson.Status, lesson.SortOrder, lesson.XpReward, lesson.VocabularyJson, lesson.UpdatedAt, []));
    }

    [HttpPut("lessons/{id:guid}")]
    [ProducesResponseType(typeof(AdminLessonNodeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateLesson(Guid id, [FromBody] UpsertLessonRequest request, CancellationToken ct)
    {
        var validation = await _lessonValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lesson is null) return NotFound();

        lesson.Title = request.Title.Trim();
        lesson.Description = request.Description?.Trim();
        lesson.SortOrder = request.SortOrder;
        lesson.XpReward = request.XpReward;
        lesson.VocabularyJson = request.VocabularyJson;
        lesson.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "LESSON_UPDATE", "Lesson", lesson.Id.ToString(), new { lesson.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new AdminLessonNodeDto(
            lesson.Id, lesson.UnitId, lesson.Title, lesson.Description, lesson.Status, lesson.SortOrder, lesson.XpReward, lesson.VocabularyJson, lesson.UpdatedAt, []));
    }

    [HttpPost("lessons/{id:guid}/duplicate")]
    [ProducesResponseType(typeof(AdminLessonNodeDto), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> DuplicateLesson(Guid id, CancellationToken ct)
    {
        var source = await _db.Lessons
            .AsNoTracking()
            .Include(l => l.Exercises.OrderBy(e => e.SortOrder))
            .FirstOrDefaultAsync(l => l.Id == id, ct);

        if (source is null) return NotFound();

        int maxSort = await _db.Lessons
            .Where(l => l.UnitId == source.UnitId)
            .MaxAsync(l => (int?)l.SortOrder, ct) ?? 0;

        var now = _clock.UtcNow;
        var clone = new Lesson
        {
            UnitId = source.UnitId,
            Title = $"{source.Title} (Bản sao)",
            Description = source.Description,
            Status = ContentStatus.Draft,
            SortOrder = maxSort + 1,
            XpReward = source.XpReward,
            VocabularyJson = source.VocabularyJson,
            CreatedAt = now,
            UpdatedAt = now
        };

        foreach (var ex in source.Exercises.OrderBy(e => e.SortOrder))
        {
            clone.Exercises.Add(new Exercise
            {
                LessonId = clone.Id,
                Type = ex.Type,
                SortOrder = ex.SortOrder,
                Prompt = ex.Prompt,
                Explanation = ex.Explanation,
                PayloadJson = ex.PayloadJson,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        _db.Lessons.Add(clone);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "LESSON_DUPLICATE", "Lesson", clone.Id.ToString(), new { sourceLessonId = id }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        var exDtos = clone.Exercises.Select(e => new ExerciseDto(
            e.Id, e.LessonId, e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson, e.UpdatedAt)).ToList();

        return StatusCode(StatusCodes.Status201Created, new AdminLessonNodeDto(
            clone.Id, clone.UnitId, clone.Title, clone.Description, clone.Status, clone.SortOrder, clone.XpReward, clone.VocabularyJson, clone.UpdatedAt, exDtos));
    }

    [HttpDelete("lessons/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteLesson(Guid id, CancellationToken ct)
    {
        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == id, ct);
        if (lesson is null) return NotFound();

        lesson.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "LESSON_DELETE", "Lesson", id.ToString(), new { lesson.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== EXERCISES ====================

    /// <summary>Soát lỗi biên tập trước khi lưu. Chỉ nhắc, người soạn vẫn có quyền lưu.</summary>
    [HttpPost("exercises/check")]
    [ProducesResponseType(typeof(IReadOnlyList<string>), StatusCodes.Status200OK)]
    public IActionResult CheckExercise([FromBody] UpsertExerciseRequest request) =>
        Ok(ContentChecker.Check(request.Type, request.Prompt, request.Explanation, request.PayloadJson));

    [HttpPost("exercises")]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateExercise([FromBody] UpsertExerciseRequest request, CancellationToken ct)
    {
        var validation = await _exerciseValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        if (!await _db.Lessons.AnyAsync(l => l.Id == request.LessonId, ct))
            return Problem(title: "PARENT_NOT_FOUND", detail: "Bài học này không còn nữa. Bạn tải lại trang nhé.", statusCode: StatusCodes.Status404NotFound);

        var now = _clock.UtcNow;
        var ex = new Exercise
        {
            LessonId = request.LessonId,
            Type = request.Type,
            SortOrder = request.SortOrder,
            Prompt = request.Prompt.Trim(),
            Explanation = request.Explanation?.Trim(),
            PayloadJson = request.PayloadJson,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Exercises.Add(ex);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "EXERCISE_CREATE", "Exercise", ex.Id.ToString(), new { ex.Type, ex.LessonId }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new ExerciseDto(
            ex.Id, ex.LessonId, ex.Type, ex.SortOrder, ex.Prompt, ex.Explanation, ex.PayloadJson, ex.UpdatedAt));
    }

    [HttpPut("exercises/{id:guid}")]
    [ProducesResponseType(typeof(ExerciseDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateExercise(Guid id, [FromBody] UpsertExerciseRequest request, CancellationToken ct)
    {
        var validation = await _exerciseValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var ex = await _db.Exercises.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ex is null) return NotFound();

        ex.Type = request.Type;
        ex.SortOrder = request.SortOrder;
        ex.Prompt = request.Prompt.Trim();
        ex.Explanation = request.Explanation?.Trim();
        ex.PayloadJson = request.PayloadJson;
        ex.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "EXERCISE_UPDATE", "Exercise", ex.Id.ToString(), new { ex.Type }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new ExerciseDto(
            ex.Id, ex.LessonId, ex.Type, ex.SortOrder, ex.Prompt, ex.Explanation, ex.PayloadJson, ex.UpdatedAt));
    }

    [HttpDelete("exercises/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteExercise(Guid id, CancellationToken ct)
    {
        var ex = await _db.Exercises.FirstOrDefaultAsync(e => e.Id == id, ct);
        if (ex is null) return NotFound();

        ex.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "EXERCISE_DELETE", "Exercise", id.ToString(), null, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== REORDER & PUBLISH ====================

    [HttpPut("content/reorder")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Reorder([FromBody] ReorderContentRequest request, CancellationToken ct)
    {
        var validation = await _reorderValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var map = request.Items.ToDictionary(i => i.Id, i => i.SortOrder);
        var ids = map.Keys.ToList();
        var now = _clock.UtcNow;

        switch (request.EntityType.ToLowerInvariant())
        {
            case "course":
                var courses = await _db.Courses.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
                foreach (var x in courses) { x.SortOrder = map[x.Id]; x.MarkUpdated(now); }
                break;
            case "unit":
                var units = await _db.Units.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
                foreach (var x in units) { x.SortOrder = map[x.Id]; x.MarkUpdated(now); }
                break;
            case "lesson":
                var lessons = await _db.Lessons.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
                foreach (var x in lessons) { x.SortOrder = map[x.Id]; x.MarkUpdated(now); }
                break;
            case "exercise":
                var exercises = await _db.Exercises.Where(x => ids.Contains(x.Id)).ToListAsync(ct);
                foreach (var x in exercises) { x.SortOrder = map[x.Id]; x.MarkUpdated(now); }
                break;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "CONTENT_REORDER", request.EntityType, null, new { count = ids.Count }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpPost("content/{entityType}/{id:guid}/publish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> Publish(string entityType, Guid id, CancellationToken ct) =>
        SetPublishStatusAsync(entityType, id, ContentStatus.Published, ct);

    [HttpPost("content/{entityType}/{id:guid}/unpublish")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> Unpublish(string entityType, Guid id, CancellationToken ct) =>
        SetPublishStatusAsync(entityType, id, ContentStatus.Draft, ct);

    private async Task<IActionResult> SetPublishStatusAsync(string entityType, Guid id, ContentStatus status, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var normalized = entityType.ToLowerInvariant();

        switch (normalized)
        {
            case "lesson":
            {
                var lesson = await _db.Lessons.Include(l => l.Exercises).FirstOrDefaultAsync(l => l.Id == id, ct);
                if (lesson is null) return NotFound();

                if (status == ContentStatus.Published && LessonPublishing.Refusal(lesson) is { } refusal)
                    return Problem(title: refusal.Title, detail: refusal.Detail, statusCode: StatusCodes.Status400BadRequest);

                lesson.Status = status;
                lesson.MarkUpdated(now);
                break;
            }
            case "unit":
            {
                var unit = await _db.Units.Include(u => u.Lessons).FirstOrDefaultAsync(u => u.Id == id, ct);
                if (unit is null) return NotFound();

                if (status == ContentStatus.Published && !unit.Lessons.Any(l => l.Status == ContentStatus.Published))
                    return Problem(title: "NO_PUBLISHED_LESSONS", detail: "Chương phải có ít nhất 1 bài học đã xuất bản.", statusCode: StatusCodes.Status400BadRequest);

                unit.Status = status;
                unit.MarkUpdated(now);
                break;
            }
            case "course":
            {
                var course = await _db.Courses.Include(c => c.Units).FirstOrDefaultAsync(c => c.Id == id, ct);
                if (course is null) return NotFound();

                if (status == ContentStatus.Published && !course.Units.Any(u => u.Status == ContentStatus.Published))
                    return Problem(title: "NO_PUBLISHED_UNITS", detail: "Khóa học phải có ít nhất 1 chương đã xuất bản.", statusCode: StatusCodes.Status400BadRequest);

                course.Status = status;
                course.MarkUpdated(now);
                break;
            }
            default:
                return Problem(title: "INVALID_ENTITY_TYPE", detail: "Chỉ hỗ trợ publish/unpublish cho course, unit hoặc lesson.", statusCode: StatusCodes.Status400BadRequest);
        }

        await _db.SaveChangesAsync(ct);
        var action = status == ContentStatus.Published ? "CONTENT_PUBLISH" : "CONTENT_UNPUBLISH";
        await _audit.RecordAsync(User.GetUserId(), action, normalized, id.ToString(), null, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== IMPORT / EXPORT ====================

    [HttpGet("courses/{id:guid}/export")]
    [ProducesResponseType(typeof(CourseImportExportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportCourse(Guid id, CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .AsSplitQuery()
            .Include(c => c.Units.OrderBy(u => u.SortOrder))
                .ThenInclude(u => u.Lessons.OrderBy(l => l.SortOrder))
                    .ThenInclude(l => l.Exercises.OrderBy(e => e.SortOrder))
            .FirstOrDefaultAsync(c => c.Id == id, ct);

        if (course is null) return NotFound();

        var dto = new CourseImportExportDto(
            course.Slug, course.Title, course.Description, course.Level, course.SortOrder, course.CoverImageUrl,
            course.Units.OrderBy(u => u.SortOrder).Select(u => new UnitImportExportDto(
                u.Title, u.Description, u.SortOrder,
                u.Lessons.OrderBy(l => l.SortOrder).Select(l => new LessonImportExportDto(
                    l.Title, l.Description, l.SortOrder, l.XpReward, l.VocabularyJson,
                    l.Exercises.OrderBy(e => e.SortOrder).Select(e => new ExerciseImportExportDto(
                        e.Type, e.SortOrder, e.Prompt, e.Explanation, e.PayloadJson)).ToList()
                )).ToList()
            )).ToList());

        return Ok(dto);
    }

    private ObjectResult InvalidImport(string detail) => Problem(title: "INVALID_IMPORT", detail: detail, statusCode: StatusCodes.Status400BadRequest);

    [HttpPost("courses/import")]
    [ProducesResponseType(typeof(AdminCourseListItemDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ImportCourse([FromBody] CourseImportExportDto payload, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(payload.Slug) || string.IsNullOrWhiteSpace(payload.Title))
            return InvalidImport("Slug và Title không được rỗng.");

        var slug = payload.Slug.Trim().ToLowerInvariant();
        string level = string.IsNullOrWhiteSpace(payload.Level) ? "Beginner" : payload.Level.Trim();
        if (!(await _courseValidator.ValidateAsync(new UpsertCourseRequest(slug, payload.Title.Trim(), payload.Description, level, payload.SortOrder, payload.CoverImageUrl), ct)).IsValid || payload.CoverImageUrl?.Trim().Length > 500)
            return InvalidImport("Thông tin khóa học trong tệp chưa đúng hoặc quá dài.");
        if (await _db.Courses.IgnoreQueryFilters().AnyAsync(c => c.Slug == slug, ct))
            return Problem(title: "SLUG_EXISTS", detail: $"Slug '{slug}' đã tồn tại.", statusCode: StatusCodes.Status409Conflict);

        var now = _clock.UtcNow;
        var course = new Course
        {
            Slug = slug,
            Title = payload.Title.Trim(),
            Description = payload.Description?.Trim(),
            Level = level,
            SortOrder = payload.SortOrder,
            CoverImageUrl = payload.CoverImageUrl?.Trim(),
            Status = ContentStatus.Draft,
            CreatedAt = now,
            UpdatedAt = now
        };

        int totalLessons = 0;
        foreach (var u in payload.Units ?? [])
        {
            if (u is null || !(await _unitValidator.ValidateAsync(new UpsertUnitRequest(course.Id, u.Title, u.Description, u.SortOrder), ct)).IsValid)
                return InvalidImport($"Chương '{u?.Title}' thiếu tên hoặc có chữ quá dài.");

            var unit = new Unit
            {
                CourseId = course.Id,
                Title = u.Title.Trim(),
                Description = u.Description?.Trim(),
                SortOrder = u.SortOrder,
                Status = ContentStatus.Draft,
                CreatedAt = now,
                UpdatedAt = now
            };

            foreach (var l in u.Lessons ?? [])
            {
                if (l is null || !(await _lessonValidator.ValidateAsync(new UpsertLessonRequest(unit.Id, l.Title, l.Description, l.SortOrder), ct)).IsValid)
                    return InvalidImport($"Bài '{l?.Title}' thiếu tên hoặc có chữ quá dài.");

                var lesson = new Lesson
                {
                    UnitId = unit.Id,
                    Title = l.Title.Trim(),
                    Description = l.Description?.Trim(),
                    SortOrder = l.SortOrder,
                    XpReward = Math.Clamp(l.XpReward, 5, 200),
                    VocabularyJson = l.VocabularyJson,
                    Status = ContentStatus.Draft,
                    CreatedAt = now,
                    UpdatedAt = now
                };

                foreach (var ex in l.Exercises ?? [])
                {
                    if (ex is null || string.IsNullOrWhiteSpace(ex.Prompt) || ex.Prompt.Length > 500 || ex.Explanation?.Length > 1000)
                        return InvalidImport($"Có câu trong bài '{l.Title}' thiếu đề bài hoặc có chữ quá dài.");

                    var (isValid, err) = ExercisePayloadValidator.Validate(ex.Type, ex.PayloadJson);
                    if (!isValid)
                        return Problem(title: "INVALID_EXERCISE", detail: $"Bài tập '{ex.Prompt}' không hợp lệ: {err}", statusCode: StatusCodes.Status400BadRequest);

                    lesson.Exercises.Add(new Exercise
                    {
                        LessonId = lesson.Id,
                        Type = ex.Type,
                        SortOrder = ex.SortOrder,
                        Prompt = ex.Prompt.Trim(),
                        Explanation = ex.Explanation?.Trim(),
                        PayloadJson = ex.PayloadJson,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }

                unit.Lessons.Add(lesson);
                totalLessons++;
            }

            course.Units.Add(unit);
        }

        _db.Courses.Add(course);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "COURSE_IMPORT", "Course", course.Id.ToString(), new { course.Slug, units = course.Units.Count, lessons = totalLessons }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new AdminCourseListItemDto(
            course.Id, course.Slug, course.Title, course.Description, course.Level, course.Status, course.SortOrder, course.CoverImageUrl, course.Units.Count, totalLessons, course.UpdatedAt));
    }
}
