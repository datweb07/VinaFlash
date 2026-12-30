using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin")]
public sealed class AdminSupportAndWorkflowController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IEconomyService _economy;
    private readonly IAiTutorService _aiTutor;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;
    private readonly IXpStreakCalculator _xpCalculator;

    public AdminSupportAndWorkflowController(
        AppDbContext db,
        IEconomyService economy,
        IAiTutorService aiTutor,
        IAuditLogService audit,
        IDateTimeProvider clock,
        IStreakService streakService,
        IXpStreakCalculator xpCalculator)
    {
        _db = db;
        _economy = economy;
        _aiTutor = aiTutor;
        _audit = audit;
        _clock = clock;
        _streakService = streakService;
        _xpCalculator = xpCalculator;
    }

    // --- 1. HỖ TRỢ NGƯỜI DÙNG (Tra cứu ví/streak & Khôi phục streak có AuditLog) ---

    [HttpGet("support/users")]
    public async Task<IActionResult> SearchSupportUsers([FromQuery] string? q = null, CancellationToken ct = default)
    {
        var query = _db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var term = q.Trim().ToLower();
            query = query.Where(u =>
                (u.Email != null && u.Email.ToLower().Contains(term)) ||
                u.DisplayName.ToLower().Contains(term));
        }

        var users = await query
            .OrderByDescending(u => u.CreatedAt)
            .Take(30)
            .Select(u => new { u.Id, u.Email, u.DisplayName, u.CreatedAt, u.IsLocked, u.LockoutEnd })
            .ToListAsync(ct);

        var ids = users.Select(u => u.Id).ToList();
        var stats = await _db.UserProfileStats.AsNoTracking()
            .Where(s => ids.Contains(s.UserId))
            .ToDictionaryAsync(s => s.UserId, ct);
        var wallets = await _db.Wallets.AsNoTracking()
            .Where(w => ids.Contains(w.UserId))
            .ToDictionaryAsync(w => w.UserId, ct);

        var streaks = await _streakService.GetEffectiveManyAsync(stats.Values.ToList(), ct);
        return Ok(users.Select(u => new
        {
            u.Id,
            u.Email,
            u.DisplayName,
            u.CreatedAt,
            isLocked = u.IsLocked || u.LockoutEnd > DateTimeOffset.UtcNow,
            currentStreak = streaks.GetValueOrDefault(u.Id),
            totalXp = stats.TryGetValue(u.Id, out var st2) ? st2.TotalXp : 0,
            coins = wallets.TryGetValue(u.Id, out var w) ? w.Coins : 0,
            gems = wallets.TryGetValue(u.Id, out var w2) ? w2.Gems : 0
        }));
    }

    [HttpGet("support/users/{userId:guid}/summary")]
    public async Task<IActionResult> GetSupportUserSummary(Guid userId, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null) return NotFound();

        var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        var wallet = await _economy.GetWalletAsync(userId, ct);
        var transactions = await _economy.GetRecentTransactionsAsync(userId, 20, ct);
        var recentActivities = await _db.DailyActivities.AsNoTracking()
            .Where(d => d.UserId == userId)
            .OrderByDescending(d => d.ActivityDateLocal)
            .Take(14)
            .ToListAsync(ct);

        return Ok(new
        {
            user = new { user.Id, user.Email, user.DisplayName, user.CreatedAt },
            stats,
            effectiveStreak = await _streakService.GetEffectiveAsync(stats, ct),
            wallet,
            transactions,
            recentActivities
        });
    }

    public sealed record RestoreStreakRequest(int RestoredStreak, string Reason);

    [HttpPost("support/users/{userId:guid}/restore-streak")]
    public async Task<IActionResult> RestoreStreak(Guid userId, [FromBody] RestoreStreakRequest request, CancellationToken ct)
    {
        if (request.RestoredStreak < 1 || request.RestoredStreak > 3650)
        {
            return Problem(title: "INVALID_STREAK", detail: "Số ngày chuỗi khôi phục không hợp lệ.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(request.Reason) || request.Reason.Trim().Length < 5)
        {
            return Problem(title: "REASON_REQUIRED", detail: "Bắt buộc nhập lý do khôi phục chuỗi ngày học.", statusCode: StatusCodes.Status400BadRequest);
        }

        var stats = await _db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (stats is null)
        {
            return Problem(title: "STREAK_NOT_STARTED", detail: "Người này chưa học bài nào nên chưa có chuỗi ngày để khôi phục.", statusCode: StatusCodes.Status404NotFound);
        }

        int oldStreak = stats.CurrentStreak;
        stats.CurrentStreak = request.RestoredStreak;
        if (stats.CurrentStreak > stats.LongestStreak)
        {
            stats.LongestStreak = stats.CurrentStreak;
        }
        stats.LastStudyDateLocal = _xpCalculator.ResolveLocalDate(_clock.UtcNow, stats.TimeZoneId);
        stats.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "SUPPORT_STREAK_RESTORE", "UserProfileStats", userId.ToString(),
            new { oldStreak, restoredStreak = stats.CurrentStreak, reason = request.Reason.Trim() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { userId, oldStreak, currentStreak = stats.CurrentStreak });
    }

    // --- 2. QUY TRÌNH NỘI DUNG: Draft -> InReview -> Published (người duyệt khác người soạn) ---

    [HttpGet("workflow/lessons")]
    public async Task<IActionResult> ListWorkflowLessons([FromQuery] ContentStatus? status = null, CancellationToken ct = default)
    {
        var me = User.GetUserId();
        var query = _db.Lessons.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(l => l.Status == status.Value);
        }

        var lessons = await query
            .OrderByDescending(l => l.UpdatedAt)
            .Take(100)
            .Select(l => new
            {
                l.Id,
                l.Title,
                status = l.Status.ToString(),
                l.AuthorUserId,
                l.ReviewedByUserId,
                l.ReviewedAtUtc,
                l.UpdatedAt,
                authorName = _db.Users.Where(u => u.Id == l.AuthorUserId).Select(u => u.DisplayName != "" ? u.DisplayName : u.Email).FirstOrDefault(),
                reviewerName = _db.Users.Where(u => u.Id == l.ReviewedByUserId).Select(u => u.DisplayName != "" ? u.DisplayName : u.Email).FirstOrDefault(),
                isMine = l.AuthorUserId == me
            })
            .ToListAsync(ct);

        return Ok(lessons);
    }

    [HttpPost("workflow/lessons/{lessonId:guid}/submit-review")]
    public async Task<IActionResult> SubmitLessonForReview(Guid lessonId, CancellationToken ct)
    {
        var lesson = await _db.Lessons.FirstOrDefaultAsync(l => l.Id == lessonId, ct);
        if (lesson is null) return NotFound();
        // Gửi duyệt một bài đang mở là gỡ bài đó khỏi app của người học
        if (lesson.Status != ContentStatus.Draft)
        {
            return Problem(title: "LESSON_NOT_DRAFT", detail: "Chỉ gửi duyệt được bài còn là bản nháp. Bạn tải lại trang nhé.", statusCode: StatusCodes.Status409Conflict);
        }

        var authorId = User.GetUserId();
        lesson.Status = ContentStatus.InReview;
        lesson.AuthorUserId = authorId;
        lesson.ReviewedByUserId = null;
        lesson.ReviewedAtUtc = null;
        lesson.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            authorId, "CONTENT_SUBMIT_REVIEW", "Lesson", lesson.Id.ToString(),
            new { lesson.Title, status = lesson.Status.ToString() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { lesson.Id, status = lesson.Status.ToString(), lesson.AuthorUserId });
    }

    [HttpPost("workflow/lessons/{lessonId:guid}/approve-publish")]
    public async Task<IActionResult> ApproveAndPublishLesson(Guid lessonId, CancellationToken ct)
    {
        var lesson = await _db.Lessons.Include(l => l.Exercises).FirstOrDefaultAsync(l => l.Id == lessonId, ct);
        if (lesson is null) return NotFound();

        if (lesson.Status != ContentStatus.InReview)
        {
            return Problem(
                title: "INVALID_WORKFLOW_STATE",
                detail: "Bài học phải ở trạng thái Chờ duyệt (InReview) trước khi xuất bản.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var reviewerId = User.GetUserId();
        if (lesson.AuthorUserId.HasValue && lesson.AuthorUserId.Value == reviewerId)
        {
            return Problem(
                title: "SEPARATION_OF_DUTIES",
                detail: "Người duyệt không được trùng với người soạn bài (nguyên tắc tách quyền duyệt nội dung).",
                statusCode: StatusCodes.Status403Forbidden);
        }

        if (LessonPublishing.Refusal(lesson) is { } refusal)
        {
            return Problem(title: refusal.Title, detail: refusal.Detail, statusCode: StatusCodes.Status400BadRequest);
        }

        var now = _clock.UtcNow;
        lesson.Status = ContentStatus.Published;
        lesson.ReviewedByUserId = reviewerId;
        lesson.ReviewedAtUtc = now;
        lesson.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            reviewerId, "CONTENT_APPROVE_PUBLISH", "Lesson", lesson.Id.ToString(),
            new { lesson.Title, lesson.AuthorUserId, lesson.ReviewedByUserId },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { lesson.Id, status = lesson.Status.ToString(), lesson.ReviewedByUserId, lesson.ReviewedAtUtc });
    }

    // --- 3. PHÂN TÍCH PHỄU, HIỆU QUẢ SỰ KIỆN & CHI PHÍ AI/SPEECH ---

    [HttpGet("analytics/funnel-and-costs")]
    public async Task<IActionResult> GetFunnelAndCosts(CancellationToken ct)
    {
        int totalUsers = await _db.Users.AsNoTracking().CountAsync(ct);
        int completedFirstLesson = await _db.LessonAttempts.AsNoTracking()
            .Where(a => a.IsPassed)
            .Select(a => a.UserId)
            .Distinct()
            .CountAsync(ct);
        int reachedStreak7 = await _db.UserProfileStats.AsNoTracking()
            .CountAsync(s => s.LongestStreak >= 7, ct);

        int activeEventParticipants = await _db.UserEventProgresses.AsNoTracking()
            .Select(p => p.UserId)
            .Distinct()
            .CountAsync(ct);

        var aiCostToday = await _aiTutor.GetAdminCostSummaryAsync(ct);
        int openReportsCount = await _db.UserReports.AsNoTracking().CountAsync(r => r.Status == ReportStatus.Open, ct);
        int openAnomaliesCount = await _db.XpAnomalyFlags.AsNoTracking().CountAsync(f => f.Status == AnomalyFlagStatus.Open, ct);

        return Ok(new
        {
            funnel = new
            {
                registeredUsers = totalUsers,
                completedFirstLesson,
                reachedStreak7Days = reachedStreak7,
                firstLessonRatePercent = totalUsers > 0 ? Math.Round(completedFirstLesson * 100.0 / totalUsers, 1) : 0,
                streak7RatePercent = totalUsers > 0 ? Math.Round(reachedStreak7 * 100.0 / totalUsers, 1) : 0
            },
            seasonalEventParticipants = activeEventParticipants,
            aiTutorCostToday = aiCostToday,
            speechCloudEstimatedCostUsd = 0m, // Phương án (a): Android SpeechRecognizer local = $0
            openReportsCount,
            openAnomaliesCount
        });
    }
}
