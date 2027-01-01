using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/notifications")]
public sealed class AdminDirectNotificationsController(
    AppDbContext db,
    INotificationService notifications,
    IDateTimeProvider clock) : ControllerBase
{
    public sealed record DirectSendRequest(
        IReadOnlyList<Guid> UserIds,
        string Title,
        string Body,
        bool InboxOnly,
        string Reason,
        Guid IdempotencyKey);

    public sealed record RecipientOutcome(
        Guid UserId,
        string DisplayName,
        string Email,
        bool InboxDelivered,
        string PushStatus,
        string? SuppressedReason,
        int ActiveDeviceTokens);

    public sealed record DirectSendResult(
        int TargetCount,
        int InboxDeliveredCount,
        int PushAcceptedCount,
        int PushNotSentCount,
        bool InboxOnly,
        IReadOnlyList<RecipientOutcome> Recipients);

    [HttpPost("direct")]
    public async Task<IActionResult> SendDirect([FromBody] DirectSendRequest request, CancellationToken ct)
    {
        var title = (request.Title ?? string.Empty).Trim();
        var body = (request.Body ?? string.Empty).Trim();
        var reason = (request.Reason ?? string.Empty).Trim();
        var ids = (request.UserIds ?? []).Where(x => x != Guid.Empty).Distinct().OrderBy(x => x).ToList();

        if (request.IdempotencyKey == Guid.Empty || ids.Count is < 1 or > 50 ||
            title.Length is < 2 or > 200 || body.Length is < 2 or > 600 || reason.Length is < 5 or > 300)
        {
            return Problem(
                title: "INVALID_DIRECT_NOTIFICATION",
                detail: "Chọn 1 đến 50 người nhận, tiêu đề 2 đến 200 ký tự, nội dung 2 đến 600 ký tự và lý do 5 đến 300 ký tự.",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { ids, title, body, request.InboxOnly, reason });

        var existingAudit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
        if (existingAudit is not null)
        {
            if (existingAudit.ActorUserId == actor && existingAudit.Action == "NOTIFICATION_DIRECT_SEND" &&
                existingAudit.MetadataJson is not null)
            {
                using var doc = JsonDocument.Parse(existingAudit.MetadataJson);
                if (doc.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature &&
                    doc.RootElement.TryGetProperty("result", out var stored))
                {
                    var replayed = JsonSerializer.Deserialize<DirectSendResult>(stored.GetRawText());
                    if (replayed is not null) return Ok(replayed);
                }
            }

            return Problem(
                title: "NOTIFICATION_KEY_REUSED",
                detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var users = await db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName, u.Email })
            .ToListAsync(ct);

        if (users.Count != ids.Count)
        {
            return Problem(
                title: "NOTIFICATION_USER_NOT_FOUND",
                detail: "Một hoặc nhiều người nhận không tồn tại trên hệ thống.",
                statusCode: StatusCodes.Status404NotFound);
        }

        if (await db.UserPrivacyCompliances.AsNoTracking()
                .AnyAsync(p => ids.Contains(p.UserId) && p.AnonymizedAtUtc != null, ct))
        {
            return Problem(
                title: "NOTIFICATION_USER_ANONYMIZED",
                detail: "Không thể gửi thông báo tới tài khoản đã ẩn danh theo yêu cầu quyền riêng tư.",
                statusCode: StatusCodes.Status409Conflict);
        }

        var tokenCounts = await db.UserDeviceTokens.AsNoTracking()
            .Where(t => ids.Contains(t.UserId) && t.IsActive)
            .GroupBy(t => t.UserId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        var userMap = users.ToDictionary(u => u.Id);
        var dedupeKey = $"direct:{request.IdempotencyKey:N}";
        var outcomes = new List<RecipientOutcome>(ids.Count);

        foreach (var userId in ids)
        {
            var u = userMap[userId];
            var activeTokens = tokenCounts.GetValueOrDefault(userId);
            var dispatch = await notifications.DispatchAsync(new NotificationDispatchRequest(
                TargetUserId: userId,
                Category: NotificationCategory.Announcement,
                Title: title,
                Body: body,
                DedupeKey: dedupeKey,
                InboxOnly: request.InboxOnly), ct);

            bool inboxDelivered = true;
            string pushStatus;
            string? suppressedReason = null;

            if (dispatch.SuppressedReason == "DUPLICATE")
            {
                var prior = await db.NotificationLogs.IgnoreQueryFilters().AsNoTracking()
                    .FirstOrDefaultAsync(l => l.UserId == userId && l.DedupeKey == dedupeKey, ct);
                inboxDelivered = prior is not null;
                pushStatus = request.InboxOnly ? "inbox_only" : prior?.WasDeliveredPush == true ? "push_accepted" : activeTokens == 0 ? "no_device_token" : "push_not_accepted";
            }
            else if (request.InboxOnly)
            {
                pushStatus = "inbox_only";
            }
            else if (dispatch.PushSent)
            {
                pushStatus = "push_accepted";
            }
            else if (!dispatch.Allowed)
            {
                pushStatus = "suppressed";
                suppressedReason = dispatch.SuppressedReason;
            }
            else if (activeTokens == 0)
            {
                pushStatus = "no_device_token";
            }
            else
            {
                pushStatus = "push_not_accepted";
            }

            outcomes.Add(new RecipientOutcome(
                userId,
                u.DisplayName ?? string.Empty,
                u.Email ?? string.Empty,
                inboxDelivered,
                pushStatus,
                suppressedReason,
                activeTokens));
        }

        var inboxCount = outcomes.Count(o => o.InboxDelivered);
        var pushCount = outcomes.Count(o => o.PushStatus == "push_accepted");
        var result = new DirectSendResult(outcomes.Count, inboxCount, pushCount, outcomes.Count - pushCount, request.InboxOnly, outcomes);
        var now = clock.UtcNow;

        db.AuditLogs.Add(new AuditLog
        {
            Id = request.IdempotencyKey,
            ActorUserId = actor,
            Action = "NOTIFICATION_DIRECT_SEND",
            EntityType = ids.Count == 1 ? "User" : "NotificationLog",
            EntityId = ids.Count == 1 ? ids[0].ToString() : request.IdempotencyKey.ToString(),
            CreatedAt = now,
            UpdatedAt = now,
            IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
            MetadataJson = JsonSerializer.Serialize(new
            {
                request = signature,
                reason,
                title,
                targetCount = result.TargetCount,
                inboxDeliveredCount = result.InboxDeliveredCount,
                pushAcceptedCount = result.PushAcceptedCount,
                inboxOnly = request.InboxOnly,
                result
            })
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            var concurrent = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (concurrent is not null && concurrent.ActorUserId == actor &&
                concurrent.Action == "NOTIFICATION_DIRECT_SEND" && concurrent.MetadataJson is not null)
            {
                using var doc = JsonDocument.Parse(concurrent.MetadataJson);
                if (doc.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature &&
                    doc.RootElement.TryGetProperty("result", out var stored))
                {
                    var replayed = JsonSerializer.Deserialize<DirectSendResult>(stored.GetRawText());
                    if (replayed is not null) return Ok(replayed);
                }
            }
            return Problem(title: "NOTIFICATION_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: StatusCodes.Status409Conflict);
        }

        return Ok(result);
    }
}
