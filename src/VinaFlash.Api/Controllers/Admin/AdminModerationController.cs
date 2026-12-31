using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/moderation")]
public sealed class AdminModerationController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IAccountStatusService _accountStatus;

    public AdminModerationController(AppDbContext db, IAuditLogService audit, IDateTimeProvider clock,
        IAccountStatusService accountStatus)
    {
        _db = db;
        _audit = audit;
        _clock = clock;
        _accountStatus = accountStatus;
    }

    [HttpGet("reports")]
    public async Task<IActionResult> ListReports([FromQuery] ReportStatus? status = null, CancellationToken ct = default)
    {
        var query = _db.UserReports.AsNoTracking().AsQueryable();
        if (status.HasValue)
        {
            query = query.Where(r => r.Status == status.Value);
        }

        // Báo cáo đang chờ luôn nằm trong 100 dòng này, kể cả khi đã cũ
        var reports = await query
            .OrderBy(r => r.Status == ReportStatus.Open ? 0 : 1).ThenByDescending(r => r.CreatedAt)
            .Take(100)
            .ToListAsync(ct);

        var userIds = reports.SelectMany(r => new[] { r.ReporterUserId, r.ReportedUserId }).Distinct().ToList();
        var users = await _db.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.DisplayName, u.Email, IsLocked = u.IsLockedNow(_clock.UtcNow) }, ct);

        var items = reports.Select(r => new
        {
            r.Id,
            r.ReporterUserId,
            reporterName = users.TryGetValue(r.ReporterUserId, out var rep) ? rep.DisplayName : "Unknown",
            r.ReportedUserId,
            reportedName = users.TryGetValue(r.ReportedUserId, out var target) ? target.DisplayName : "Unknown",
            reportedLocked = users.TryGetValue(r.ReportedUserId, out var t2) && t2.IsLocked,
            reason = r.Reason.ToString(),
            r.Details,
            status = r.Status.ToString(),
            r.CreatedAt,
            r.ReviewedAtUtc
        });

        return Ok(items);
    }

    public sealed record ResolveReportRequest(
        ReportStatus ResolutionStatus,
        string ActionNote,
        bool LockReportedUser = false,
        int LockDays = 7);

    [HttpPost("reports/{reportId:guid}/resolve")]
    public async Task<IActionResult> ResolveReport(Guid reportId, [FromBody] ResolveReportRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ActionNote))
        {
            return Problem(title: "NOTE_REQUIRED", detail: "Bắt buộc ghi rõ ghi chú xử lý báo cáo.", statusCode: StatusCodes.Status400BadRequest);
        }

        var report = await _db.UserReports.FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null)
        {
            return NotFound();
        }

        var adminId = User.GetUserId();
        var now = _clock.UtcNow;
        if (request.LockReportedUser && await _accountStatus.IsAdminAsync(report.ReportedUserId, ct))
        {
            return Problem(title: "REPORTED_IS_ADMIN", detail: "Đây là tài khoản quản trị. Hãy hạ quyền ở trang Người dùng trước rồi mới khóa.", statusCode: StatusCodes.Status409Conflict);
        }

        report.Status = request.ResolutionStatus;
        report.ReviewedByAdminId = adminId;
        report.ReviewedAtUtc = now;
        report.MarkUpdated(now);

        if (request.LockReportedUser)
        {
            var reportedUser = await _db.Users.FirstOrDefaultAsync(u => u.Id == report.ReportedUserId, ct);
            if (reportedUser is not null)
            {
                reportedUser.LockoutEnabled = true;
                // Đang bị khóa lâu hơn thì giữ nguyên, không rút ngắn
                var until = new DateTimeOffset(now).AddDays(Math.Clamp(request.LockDays, 1, 365));
                if (reportedUser.LockoutEnd is null || reportedUser.LockoutEnd < until)
                {
                    // Ghi chú xử lý là để quản trị viên đọc với nhau, nên người bị khóa chỉ thấy loại vi phạm
                    if (!reportedUser.IsLocked) reportedUser.LockReason = ReasonOf(report.Reason);
                    reportedUser.LockoutEnd = until;
                    reportedUser.ConcurrencyStamp = Guid.NewGuid().ToString();
                }
            }
        }

        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(report.ReportedUserId);

        await _audit.RecordAsync(
            adminId, "MODERATION_REPORT_RESOLVE", "UserReport", report.Id.ToString(),
            new { report.ReportedUserId, request.ResolutionStatus, request.LockReportedUser, note = request.ActionNote.Trim() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { report.Id, status = report.Status.ToString(), request.LockReportedUser });
    }

    private static string? ReasonOf(ReportReason reason) => reason switch
    {
        ReportReason.InappropriateName => "tên hiển thị không phù hợp",
        ReportReason.Spam => "làm phiền người khác",
        ReportReason.Harassment => "quấy rối người khác",
        ReportReason.Cheating => "gian lận điểm",
        _ => null
    };

    /// <summary>Câu AI viết bị người học báo. Đang chờ xếp trước.</summary>
    [HttpGet("ai-reports")]
    public async Task<IActionResult> ListAiReports(CancellationToken ct)
    {
        var reports = await _db.AiReports.AsNoTracking()
            .OrderBy(r => r.Status == ReportStatus.Open ? 0 : 1).ThenByDescending(r => r.CreatedAt)
            .Take(100).ToListAsync(ct);
        var ids = reports.Select(r => r.UserId).Distinct().ToList();
        var names = await _db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        return Ok(reports.Select(r => new
        {
            r.Id, r.UserId, reporterName = names.GetValueOrDefault(r.UserId, "Unknown"),
            source = r.Source.ToString(), reason = r.Reason.ToString(), r.AiText, r.AskedText,
            status = r.Status.ToString(), r.CreatedAt, r.ReviewedAtUtc
        }));
    }

    public sealed record ResolveAiReportRequest(string ActionNote, bool RemoveText = false);

    /// <summary>Đóng báo cáo. <c>RemoveText</c>: lời giải thích dùng chung cho mọi người học thì bỏ đi, lần hỏi sau AI soạn lại.</summary>
    [HttpPost("ai-reports/{reportId:guid}/resolve")]
    public async Task<IActionResult> ResolveAiReport(Guid reportId, [FromBody] ResolveAiReportRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.ActionNote))
        {
            return Problem(title: "NOTE_REQUIRED", detail: "Bắt buộc ghi rõ ghi chú xử lý báo cáo.", statusCode: StatusCodes.Status400BadRequest);
        }

        var report = await _db.AiReports.FirstOrDefaultAsync(r => r.Id == reportId, ct);
        if (report is null) return NotFound();
        var now = _clock.UtcNow;
        report.Status = request.RemoveText ? ReportStatus.ActionTaken : ReportStatus.Reviewed;
        report.ReviewedByAdminId = User.GetUserId();
        report.ReviewedAtUtc = now;
        report.MarkUpdated(now);
        if (request.RemoveText && report.Source == AiReportSource.Explanation)
        {
            // Xóa hẳn: dòng cũ còn đó thì khóa duy nhất không cho lưu lời giải mới
            var shared = await _db.AiExplanations.IgnoreQueryFilters().Where(e => e.ExerciseId == report.SubjectId && e.TextVi == report.AiText).ToListAsync(ct);
            _db.AiExplanations.RemoveRange(shared);
        }

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(
            User.GetUserId(), "MODERATION_AI_REPORT_RESOLVE", "AiReport", report.Id.ToString(),
            new { source = report.Source.ToString(), request.RemoveText, note = request.ActionNote.Trim() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Ok(new { report.Id, status = report.Status.ToString() });
    }

    public sealed record HideFeedEventRequest(string Reason);

    [HttpPost("feed/{eventId:guid}/hide")]
    public async Task<IActionResult> HideFeedEvent(Guid eventId, [FromBody] HideFeedEventRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Problem(title: "REASON_REQUIRED", detail: "Bắt buộc nhập lý do ẩn mục trên bảng tin.", statusCode: StatusCodes.Status400BadRequest);
        }

        var ev = await _db.ActivityEvents.FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            return NotFound();
        }

        ev.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "MODERATION_FEED_HIDE", "ActivityEvent", ev.Id.ToString(),
            new { ev.UserId, reason = request.Reason.Trim() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { hidden = true, eventId = ev.Id });
    }

    public sealed record SanitizeDisplayNameRequest(string Reason, string? ReplacementName = null);

    [HttpPost("users/{userId:guid}/sanitize-display-name")]
    public async Task<IActionResult> SanitizeDisplayName(Guid userId, [FromBody] SanitizeDisplayNameRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Reason))
        {
            return Problem(title: "REASON_REQUIRED", detail: "Bắt buộc nhập lý do đặt lại tên hiển thị.", statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null)
        {
            return NotFound();
        }

        string oldName = user.DisplayName;
        user.DisplayName = string.IsNullOrWhiteSpace(request.ReplacementName)
            ? $"Học viên {user.Id.ToString("N")[..6]}"
            : request.ReplacementName.Trim();

        await _db.SaveChangesAsync(ct);

        await _audit.RecordAsync(
            User.GetUserId(), "MODERATION_SANITIZE_NAME", "AppUser", user.Id.ToString(),
            new { oldName, newName = user.DisplayName, reason = request.Reason.Trim() },
            HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new { userId = user.Id, displayName = user.DisplayName });
    }

    [HttpGet("history")]
    public async Task<IActionResult> GetModerationHistory([FromQuery] int limit = 50, CancellationToken ct = default)
    {
        var logs = await _db.AuditLogs.AsNoTracking()
            .Where(a => a.Action.StartsWith("MODERATION_"))
            .OrderByDescending(a => a.CreatedAt)
            .Take(Math.Clamp(limit, 1, 200))
            .ToListAsync(ct);

        return Ok(logs);
    }
}
