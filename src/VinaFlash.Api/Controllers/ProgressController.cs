using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ProgressController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly ILessonProgressService _progressService;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<SubmitLessonAttemptRequest> _attemptValidator;
    private readonly IValidator<UpdateLearningPreferencesRequest> _preferencesValidator;

    public ProgressController(
        AppDbContext db,
        ILessonProgressService progressService,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock,
        IValidator<SubmitLessonAttemptRequest> attemptValidator,
        IValidator<UpdateLearningPreferencesRequest> preferencesValidator)
    {
        _db = db;
        _progressService = progressService;
        _xpCalculator = xpCalculator;
        _clock = clock;
        _attemptValidator = attemptValidator;
        _preferencesValidator = preferencesValidator;
    }

    [HttpPost("attempts")]
    [EnableRateLimiting("attempt-submit")]
    [ProducesResponseType(typeof(LessonAttemptResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitAttempt([FromBody] SubmitLessonAttemptRequest request, CancellationToken ct)
    {
        var validation = await _attemptValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        var result = await _progressService.SubmitAttemptAsync(userId, request, ct);
        if (!result.IsSuccess)
        {
            int status = result.ErrorCode switch
            {
                "LESSON_NOT_FOUND" => StatusCodes.Status404NotFound,
                "ATTEMPT_ID_CONFLICT" => StatusCodes.Status409Conflict,
                _ => StatusCodes.Status400BadRequest
            };
            return Problem(title: result.ErrorCode, detail: result.ErrorMessage, statusCode: status);
        }

        return Ok(result.Value);
    }

    [HttpGet("summary")]
    [ProducesResponseType(typeof(UserProgressSummaryDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSummary(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var todayLocal = _xpCalculator.ResolveLocalDate(_clock.UtcNow, stats.TimeZoneId);

        var todayActivity = await _db.DailyActivities
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.UserId == userId && d.ActivityDateLocal == todayLocal, ct);

        int todayXp = todayActivity?.XpEarned ?? 0;
        int todayLessons = todayActivity?.LessonsCompleted ?? 0;
        int todayReviews = await _db.ReviewLogs
            .AsNoTracking()
            .CountAsync(r => r.UserId == userId && r.ReviewedAt >= _clock.UtcNow.Date.AddHours(-14), ct);

        int completedLessonsCount = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);

        int totalAttemptsCount = await _db.LessonAttempts
            .AsNoTracking()
            .CountAsync(a => a.UserId == userId, ct);

        bool heartsEnabled = await _progressService.IsHeartsEnabledAsync(ct);

        var dailyQuests = new List<DailyQuestDto>
        {
            new("DAILY_XP", $"Đạt mục tiêu {stats.DailyGoalXp} XP hôm nay", todayXp, stats.DailyGoalXp, todayXp >= stats.DailyGoalXp),
            new("DAILY_LESSON", "Hoàn thành 1 bài học", todayLessons, 1, todayLessons >= 1),
            new("DAILY_REVIEW", "Ôn tập 5 thẻ từ vựng", Math.Min(todayReviews, 5), 5, todayReviews >= 5)
        };

        return Ok(new UserProgressSummaryDto(
            TotalXp: stats.TotalXp,
            TodayXp: todayXp,
            DailyGoalXp: stats.DailyGoalXp,
            CurrentStreak: stats.CurrentStreak,
            LongestStreak: stats.LongestStreak,
            TimeZoneId: stats.TimeZoneId,
            LastStudyDateLocal: stats.LastStudyDateLocal,
            CompletedLessonsCount: completedLessonsCount,
            TotalAttemptsCount: totalAttemptsCount,
            HeartsEnabled: heartsEnabled,
            HeartsCurrent: stats.HeartsCurrent,
            DailyQuests: dailyQuests));
    }

    [HttpPut("preferences")]
    [ProducesResponseType(typeof(UserProgressSummaryDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> UpdatePreferences([FromBody] UpdateLearningPreferencesRequest request, CancellationToken ct)
    {
        var validation = await _preferencesValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        stats.DailyGoalXp = request.DailyGoalXp;
        stats.TimeZoneId = request.TimeZoneId.Trim();
        stats.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        return await GetSummary(ct);
    }

    [HttpGet("achievements")]
    [ProducesResponseType(typeof(IReadOnlyList<AchievementProgressDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAchievements(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);

        var achievements = await _db.Achievements
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderBy(a => a.RuleType)
            .ThenBy(a => a.Threshold)
            .ToListAsync(ct);

        var unlockedMap = await _db.UserAchievements
            .AsNoTracking()
            .Where(ua => ua.UserId == userId)
            .ToDictionaryAsync(ua => ua.AchievementId, ua => ua.UnlockedAt, ct);

        int lessonsCompleted = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);

        int perfectLessons = await _db.LessonAttempts
            .AsNoTracking()
            .CountAsync(a => a.UserId == userId && a.TotalQuestions > 0 && a.CorrectCount == a.TotalQuestions, ct);

        int cardsReviewed = await _db.ReviewLogs
            .AsNoTracking()
            .CountAsync(r => r.UserId == userId, ct);

        var result = achievements.Select(a =>
        {
            int currentValue = a.RuleType switch
            {
                AchievementRuleType.LessonsCompleted => lessonsCompleted,
                AchievementRuleType.TotalXp => stats.TotalXp,
                AchievementRuleType.StreakDays => Math.Max(stats.CurrentStreak, stats.LongestStreak),
                AchievementRuleType.PerfectLessons => perfectLessons,
                AchievementRuleType.CardsReviewed => cardsReviewed,
                _ => 0
            };

            bool isUnlocked = unlockedMap.TryGetValue(a.Id, out var unlockedAt);
            return new AchievementProgressDto(
                a.Id, a.Code, a.Title, a.Description, a.IconName,
                a.RuleType, a.Threshold, Math.Min(currentValue, a.Threshold),
                isUnlocked, isUnlocked ? unlockedAt : null);
        }).ToList();

        return Ok(result);
    }
}
