using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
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
    private readonly IStreakService _streakService;
    private readonly IAchievementAndQuestService _questService;

    public ProgressController(
        AppDbContext db,
        ILessonProgressService progressService,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock,
        IValidator<SubmitLessonAttemptRequest> attemptValidator,
        IValidator<UpdateLearningPreferencesRequest> preferencesValidator,
        IStreakService streakService,
        IAchievementAndQuestService questService)
    {
        _questService = questService;
        _db = db;
        _progressService = progressService;
        _xpCalculator = xpCalculator;
        _clock = clock;
        _attemptValidator = attemptValidator;
        _preferencesValidator = preferencesValidator;
        _streakService = streakService;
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

    public const int ChestCoins = 30;
    public const int ChestGems = 5;

    /// <summary>Mở rương cuối chương: chỉ khi đã đạt mọi bài trong chương, mỗi người một lần.</summary>
    [HttpPost("units/{unitId:guid}/chest")]
    [ProducesResponseType(typeof(UnitChestDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> OpenUnitChest(Guid unitId, [FromServices] IEconomyService economy, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var lessonIds = await _db.Lessons.AsNoTracking()
            .Where(l => l.UnitId == unitId && l.Status == ContentStatus.Published)
            .Select(l => l.Id)
            .ToListAsync(ct);
        if (lessonIds.Count == 0)
        {
            return Problem(title: "UNIT_NOT_FOUND", detail: "Không tìm thấy chương này.", statusCode: StatusCodes.Status404NotFound);
        }

        int passed = await _db.LessonAttempts.AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed && lessonIds.Contains(a.LessonId))
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);
        if (passed < lessonIds.Count)
        {
            return Problem(title: "UNIT_NOT_COMPLETED", detail: "Hãy học xong mọi bài trong chương trước.", statusCode: StatusCodes.Status409Conflict);
        }

        var coinKey = $"unit_chest_coin:{userId:N}:{unitId:N}";
        bool opened = await _db.WalletTransactions.AsNoTracking().AnyAsync(t => t.IdempotencyKey == coinKey, ct);

        // Gọi lại cũng an toàn: khóa chống trùng giữ cho mỗi loại chỉ cộng một lần
        await economy.CreditAsync(userId, CurrencyType.Coin, ChestCoins, WalletTransactionReason.UnitChest, coinKey,
            referenceId: unitId.ToString(), note: "Rương cuối chương", enforceDailyCoinCap: false, ct: ct);
        await economy.CreditAsync(userId, CurrencyType.Gem, ChestGems, WalletTransactionReason.UnitChest,
            $"unit_chest_gem:{userId:N}:{unitId:N}", referenceId: unitId.ToString(), note: "Rương cuối chương",
            enforceDailyCoinCap: false, ct: ct);

        return Ok(new UnitChestDto(opened, opened ? 0 : ChestCoins, opened ? 0 : ChestGems));
    }

    [HttpGet("streak-calendar")]
    [ProducesResponseType(typeof(StreakCalendarDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStreakCalendar([FromQuery] int year, [FromQuery] int month, CancellationToken ct)
    {
        if (year is < 2000 or > 2100 || month is < 1 or > 12)
        {
            return Problem(title: "INVALID_MONTH", detail: "Tháng không hợp lệ.", statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = User.GetUserId();
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var now = _clock.UtcNow;
        var today = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);
        var first = new DateOnly(year, month, 1);
        var last = first.AddMonths(1).AddDays(-1);

        var studyDays = await _db.DailyActivities.AsNoTracking()
            .Where(d => d.UserId == userId && d.ActivityDateLocal >= first && d.ActivityDateLocal <= last && d.XpEarned > 0)
            .Select(d => d.ActivityDateLocal)
            .ToListAsync(ct);
        var freezeDays = await _db.StreakFreezeUsages.AsNoTracking()
            .Where(u => u.UserId == userId && u.DateLocal >= first && u.DateLocal <= last)
            .Select(u => u.DateLocal)
            .ToListAsync(ct);
        var freezes = await _db.UserInventoryItems.AsNoTracking()
            .Where(i => i.UserId == userId && i.Quantity > 0 && (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) &&
                i.ShopItem != null && i.ShopItem.Category == ShopItemCategory.StreakFreeze)
            .SumAsync(i => i.Quantity, ct);

        return Ok(new StreakCalendarDto(year, month, studyDays, freezeDays,
            await _streakService.GetEffectiveAsync(stats, ct), stats.LongestStreak, freezes, stats.LastStudyDateLocal >= today));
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

        // Cùng một nguồn với api/quests; trường DailyQuests giữ lại cho APK cũ
        var dailyQuests = (await _questService.GetQuestsAsync(userId, ct))
            .Where(q => q.Period == QuestPeriod.Daily)
            .Select(q => new DailyQuestDto(q.Code, q.Title, q.CurrentValue, q.TargetValue, q.IsCompleted))
            .ToList();

        return Ok(new UserProgressSummaryDto(
            TotalXp: stats.TotalXp,
            TodayXp: todayXp,
            DailyGoalXp: stats.DailyGoalXp,
            CurrentStreak: await _streakService.GetEffectiveAsync(stats, ct),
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
        if (request.SpeakingEnabled is { } speaking) stats.SpeakingDisabled = !speaking;
        stats.TimeZoneId = request.TimeZoneId.Trim();
        stats.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        return await GetSummary(ct);
    }

    /// <summary>
    /// Nộp kết quả kiểm tra xếp lớp: cho phép bỏ qua các bài đầu, không ghi là đã học và không có XP.
    /// </summary>
    [HttpPost("placement")]
    [ProducesResponseType(typeof(PlacementResultDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> SubmitPlacement([FromBody] SubmitPlacementRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        int count = request.SkipAhead ? PlacementPolicy.LessonsToSkip(request.TotalQuestions, request.CorrectCount) : 0;
        var lessonIds = await _db.Lessons
            .AsNoTracking()
            .Where(l => l.Status == ContentStatus.Published && l.Unit != null && l.Unit.CourseId == request.CourseId)
            .OrderBy(l => l.Unit!.SortOrder)
            .ThenBy(l => l.SortOrder)
            .Take(count)
            .Select(l => l.Id)
            .ToListAsync(ct);
        await SetSkipsAsync(userId, request.CourseId, lessonIds, ct);

        double percent = request.TotalQuestions > 0
            ? Math.Round(100.0 * Math.Clamp(request.CorrectCount, 0, request.TotalQuestions) / request.TotalQuestions)
            : 0;
        string level = count switch { 3 => "A1+ · Học từ Chương 2", 1 => "A1 · Học từ Bài 2", _ => "A0 · Bắt đầu từ Bài 1" };
        string msg = count > 0
            ? $"Chúc mừng! Bạn đạt {percent}% và có thể học tiếp từ {(count == 3 ? "chương 2" : "bài 2")}."
            : "Bạn nên bắt đầu từ Bài 1 để xây dựng nền tảng vững chắc nhất.";

        return Ok(new PlacementResultDto(level, count, msg));
    }

    /// <summary>Người học chọn "Học từ đầu": bỏ các bài đang được mở sẵn.</summary>
    [HttpDelete("placement/{courseId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> ResetPlacement(Guid courseId, CancellationToken ct)
    {
        await SetSkipsAsync(User.GetUserId(), courseId, [], ct);
        return NoContent();
    }

    private async Task SetSkipsAsync(Guid userId, Guid courseId, IReadOnlyList<Guid> lessonIds, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var existing = await _db.PlacementSkips.IgnoreQueryFilters()
            .Where(s => s.UserId == userId && s.Lesson!.Unit!.CourseId == courseId)
            .ToListAsync(ct);
        foreach (var skip in existing.Where(s => s.IsDeleted == lessonIds.Contains(s.LessonId)))
        {
            skip.IsDeleted = !skip.IsDeleted;
            skip.MarkUpdated(now);
        }

        _db.PlacementSkips.AddRange(lessonIds
            .Except(existing.Select(s => s.LessonId))
            .Select(id => new VinaFlash.Domain.Entities.PlacementSkip { UserId = userId, LessonId = id, CreatedAt = now, UpdatedAt = now }));
        await _db.SaveChangesAsync(ct);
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
