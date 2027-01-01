using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/users/{id:guid}/profile/security")]
public sealed class AdminUserSecurityController(
    AppDbContext db,
    UserManager<AppUser> users,
    IPasswordService passwords,
    IDateTimeProvider clock) : ControllerBase
{
    public sealed record ResetCodeRow(Guid Id, DateTime CreatedAtUtc, DateTime ExpiresAtUtc, DateTime? UsedAtUtc, int Attempts);

    public sealed record SecurityInfo(string Email, bool EmailConfirmed, bool HasPassword, bool IsLocked, DateTimeOffset? LockoutEnd,
        bool ResetEmailConfigured, int ActiveRefreshTokenCount, IReadOnlyList<ResetCodeRow> RecentPasswordResets);

    public sealed record PrivacyInfo(bool Initialized, string DeletionStatus, DateTime? DeletionRequestedAtUtc,
        DateTime? ScheduledAnonymizationAtUtc, DateTime? AnonymizedAtUtc, string? DeletionReason,
        string? PolicyVersionAccepted, DateTime? PolicyAcceptedAtUtc, bool IsUnder16,
        bool MicrophoneConsentGranted, bool AiTutorConsentGranted, bool AnalyticsConsentGranted, bool AiMemoryOff);

    public sealed record AiUsageDayRow(DateOnly DateUtc, int TurnsUsed, int PromptTokens, int CompletionTokens, decimal EstimatedCostUsd);
    public sealed record AiSessionRow(Guid Id, string ScenarioTitle, string CefrLevel, string Status, int TurnCount, decimal EstimatedCostUsd, DateTime CreatedAtUtc, DateTime? CompletedAtUtc);
    public sealed record ActiveAiRestriction(Guid Id, string Reason, DateTime StartsAtUtc, DateTime? EndsAtUtc, string CreatedByName);

    public sealed record AiUsageInfo(int TotalTurns, int TotalPromptTokens, int TotalCompletionTokens, decimal TotalEstimatedCostUsd,
        int SessionCount, int MemoryCount, int OpenReportCount, ActiveAiRestriction? ActiveRestriction,
        IReadOnlyList<AiUsageDayRow> DailyLogs, IReadOnlyList<AiSessionRow> RecentSessions);

    public sealed record SecuritySnapshot(SecurityInfo Security, PrivacyInfo Privacy, AiUsageInfo AiUsage);

    public sealed record SendResetRequest(string Reason, Guid IdempotencyKey);

    [HttpGet]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        var now = clock.UtcNow;
        var hasPassword = !string.IsNullOrEmpty(user.PasswordHash);
        var activeTokens = await db.RefreshTokens.AsNoTracking()
            .CountAsync(t => t.UserId == id && t.RevokedAt == null && t.ExpiresAt > now, ct);
        var resets = await db.PasswordResetCodes.AsNoTracking()
            .Where(c => c.UserId == id)
            .OrderByDescending(c => c.CreatedAt)
            .Take(10)
            .Select(c => new ResetCodeRow(c.Id, c.CreatedAt, c.ExpiresAtUtc, c.UsedAtUtc, c.Attempts))
            .ToListAsync(ct);

        var compliance = await db.UserPrivacyCompliances.AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == id, ct);
        var deletionStatus = compliance?.AnonymizedAtUtc is not null ? "anonymized"
            : compliance?.DeletionRequestedAtUtc is not null ? "pending_deletion"
            : "none";

        var privacy = compliance is null
            ? new PrivacyInfo(false, "none", null, null, null, null, null, null, false, false, false, false, false)
            : new PrivacyInfo(true, deletionStatus, compliance.DeletionRequestedAtUtc, compliance.ScheduledAnonymizationAtUtc,
                compliance.AnonymizedAtUtc, compliance.DeletionReason,
                string.IsNullOrWhiteSpace(compliance.PolicyVersionAccepted) ? null : compliance.PolicyVersionAccepted,
                compliance.PolicyAcceptedAtUtc, compliance.IsUnder16, compliance.MicrophoneConsentGranted,
                compliance.AiTutorConsentGranted, compliance.AnalyticsConsentGranted, compliance.AiMemoryOff);

        var allUsage = await db.AiTutorUsageLogs.AsNoTracking()
            .Where(u => u.UserId == id)
            .OrderByDescending(u => u.UsageDateUtc)
            .ToListAsync(ct);

        var sessionCount = await db.AiTutorSessions.AsNoTracking().CountAsync(s => s.UserId == id, ct);
        var memoryCount = await db.AiMemories.AsNoTracking().CountAsync(m => m.UserId == id, ct);
        var openReportCount = await db.AiReports.AsNoTracking().CountAsync(r => r.UserId == id && r.ReviewedAtUtc == null, ct);

        var recentSessions = (await db.AiTutorSessions.AsNoTracking()
            .Where(s => s.UserId == id)
            .OrderByDescending(s => s.CreatedAt)
            .Take(20)
            .Select(s => new { s.Id, s.ScenarioTitle, s.CefrLevel, s.Status, s.TurnCount, s.EstimatedCostUsd, s.CreatedAt, s.CompletedAtUtc })
            .ToListAsync(ct))
            .Select(s => new AiSessionRow(s.Id, s.ScenarioTitle, s.CefrLevel, s.Status.ToString(), s.TurnCount, s.EstimatedCostUsd, s.CreatedAt, s.CompletedAtUtc))
            .ToList();

        var activeRestrictionRow = await db.UserBehaviorRestrictions.AsNoTracking()
            .Where(r => r.UserId == id && r.Behavior == RestrictedBehavior.Ai && r.RevokedAtUtc == null && r.StartsAtUtc <= now && (r.EndsAtUtc == null || r.EndsAtUtc > now))
            .OrderByDescending(r => r.StartsAtUtc)
            .FirstOrDefaultAsync(ct);
        ActiveAiRestriction? activeAiRestriction = null;
        if (activeRestrictionRow is not null)
        {
            var createdByName = await db.Users.AsNoTracking()
                .Where(u => u.Id == activeRestrictionRow.CreatedByAdminId)
                .Select(u => u.DisplayName ?? u.Email ?? "")
                .FirstOrDefaultAsync(ct) ?? string.Empty;
            activeAiRestriction = new ActiveAiRestriction(
                activeRestrictionRow.Id, activeRestrictionRow.Reason, activeRestrictionRow.StartsAtUtc, activeRestrictionRow.EndsAtUtc, createdByName);
        }

        var security = new SecurityInfo(user.Email ?? string.Empty, user.EmailConfirmed, hasPassword,
            user.IsLockedNow(now), user.LockoutEnd, passwords.ResetAvailable, activeTokens, resets);

        var aiUsage = new AiUsageInfo(
            allUsage.Sum(u => u.TurnsUsed),
            allUsage.Sum(u => u.TotalPromptTokens),
            allUsage.Sum(u => u.TotalCompletionTokens),
            allUsage.Sum(u => u.TotalEstimatedCostUsd),
            sessionCount,
            memoryCount,
            openReportCount,
            activeAiRestriction,
            allUsage.Take(30).Select(u => new AiUsageDayRow(u.UsageDateUtc, u.TurnsUsed, u.TotalPromptTokens, u.TotalCompletionTokens, u.TotalEstimatedCostUsd)).ToList(),
            recentSessions);

        return Ok(new SecuritySnapshot(security, privacy, aiUsage));
    }

    [HttpPost("password-reset")]
    public async Task<IActionResult> SendPasswordReset(Guid id, [FromBody] SendResetRequest request, CancellationToken ct)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || reason.Length is < 5 or > 300)
        {
            return Problem(title: "INVALID_SECURITY_ACTION", detail: "Lý do cần từ 5 đến 300 ký tự và phải có mã chống gửi trùng.", statusCode: 400);
        }

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { id, reason });

        var prior = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
        if (prior is not null)
        {
            if (prior.ActorUserId == actor && prior.Action == "USER_PASSWORD_RESET_SEND" &&
                prior.EntityType == "User" && prior.EntityId == id.ToString() && prior.MetadataJson is not null)
            {
                using var doc = JsonDocument.Parse(prior.MetadataJson);
                if (doc.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature)
                    return NoContent();
            }
            return Problem(title: "SECURITY_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: 409);
        }

        var user = await users.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();
        if (string.IsNullOrWhiteSpace(user.Email))
            return Problem(title: "SECURITY_NO_EMAIL", detail: "Tài khoản này chưa có địa chỉ email.", statusCode: 400);

        if (await db.UserPrivacyCompliances.AsNoTracking().AnyAsync(p => p.UserId == id && p.AnonymizedAtUtc != null, ct))
            return Problem(title: "SECURITY_USER_ANONYMIZED", detail: "Tài khoản đã ẩn danh nên không thể gửi email đặt lại mật khẩu.", statusCode: 409);

        var now = clock.UtcNow;
        if (user.IsLockedNow(now))
            return Problem(title: "SECURITY_USER_LOCKED", detail: "Tài khoản đang bị khóa nên luồng đặt lại mật khẩu bị chặn. Hãy mở khóa trước nếu cần.", statusCode: 409);

        if (!passwords.ResetAvailable)
            return Problem(title: "SECURITY_EMAIL_NOT_CONFIGURED", detail: "Hệ thống chưa cấu hình gửi email đặt lại mật khẩu.", statusCode: 503);

        var recent = await db.PasswordResetCodes.AsNoTracking()
            .Where(c => c.UserId == id && c.CreatedAt > now.AddDays(-1))
            .Select(c => c.CreatedAt)
            .ToListAsync(ct);
        if (recent.Count >= PasswordService.MaxCodesPerDay || recent.Any(at => at > now.AddMinutes(-1)))
            return Problem(title: "SECURITY_RESET_RATE_LIMITED", detail: "Người dùng này vừa nhận mã đặt lại mật khẩu hoặc đã chạm giới hạn 5 mã trong 24 giờ.", statusCode: 429);

        var sent = await passwords.RequestResetAsync(new ForgotPasswordRequest(user.Email), ct);
        if (!sent.IsSuccess)
            return Problem(title: sent.ErrorCode ?? "SECURITY_EMAIL_NOT_CONFIGURED", detail: sent.ErrorMessage, statusCode: 503);

        db.AuditLogs.Add(new AuditLog
        {
            Id = request.IdempotencyKey,
            ActorUserId = actor,
            Action = "USER_PASSWORD_RESET_SEND",
            EntityType = "User",
            EntityId = id.ToString(),
            CreatedAt = now,
            UpdatedAt = now,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            MetadataJson = JsonSerializer.Serialize(new { request = signature, reason, email = user.Email })
        });
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
