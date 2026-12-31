using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/users/{id:guid}/restrictions")]
public sealed class AdminUserRestrictionsController(AppDbContext db, IDateTimeProvider clock, IAuditLogService audit) : ControllerBase
{
    public sealed record CreateRestrictionRequest(string Behavior, string Reason, DateTimeOffset? EndsAtUtc, Guid IdempotencyKey);
    public sealed record RevokeRestrictionRequest(string Reason, Guid IdempotencyKey);
    public sealed record RestrictionDto(Guid Id, string Behavior, string Reason, DateTime StartsAtUtc, DateTime? EndsAtUtc,
        Guid CreatedByAdminId, string CreatedByName, DateTime? RevokedAtUtc, Guid? RevokedByAdminId, string? RevokedByName,
        string? RevokeReason, string Status);

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<RestrictionDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!await db.Users.AnyAsync(u => u.Id == id, ct)) return NotFound();
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var query = db.UserBehaviorRestrictions.AsNoTracking().Where(r => r.UserId == id);
        var count = await query.CountAsync(ct);
        var now = clock.UtcNow;
        var rows = await Project(query.OrderByDescending(r => r.RevokedAtUtc == null && r.StartsAtUtc <= now && (r.EndsAtUtc == null || r.EndsAtUtc > now))
            .ThenByDescending(r => r.StartsAtUtc).ThenByDescending(r => r.Id))
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<RestrictionDto>(rows, page, pageSize, count, (int)Math.Ceiling((double)count / pageSize)));
    }

    [HttpPost]
    [ProducesResponseType(typeof(RestrictionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Create(Guid id, [FromBody] CreateRestrictionRequest request, CancellationToken ct)
    {
        string reason = request.Reason?.Trim() ?? "";
        if (reason.Length is < 5 or > 300) return Failure("REASON_REQUIRED", "Lý do phải có từ 5 đến 300 ký tự.", 400);
        if (request.IdempotencyKey == Guid.Empty) return Failure("MISSING_IDEMPOTENCY_KEY", "Thiếu mã chống thực hiện trùng.", 400);
        if (!Enum.TryParse<RestrictedBehavior>(request.Behavior, out var behavior) || !Enum.IsDefined(behavior) || behavior.ToString() != request.Behavior)
            return Failure("INVALID_RESTRICTION_BEHAVIOR", "Hành vi hạn chế không hợp lệ.", 400);
        if (!await db.Users.AnyAsync(u => u.Id == id, ct)) return NotFound();
        var actor = User.GetUserId();
        DateTime? end = request.EndsAtUtc is { } date ? DateTimeOffset.FromUnixTimeMilliseconds(date.ToUnixTimeMilliseconds()).UtcDateTime : null;

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var replay = await db.UserBehaviorRestrictions.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == id && r.IdempotencyKey == request.IdempotencyKey, ct);
            if (replay is not null) return await ReplayAsync(replay, ct);
            var now = clock.UtcNow;
            if (end <= now) return Failure("INVALID_RESTRICTION_EXPIRY", "Thời hạn phải ở tương lai.", 400);
            var active = await db.UserBehaviorRestrictions.AsNoTracking()
                .FirstOrDefaultAsync(r => r.UserId == id && r.Behavior == behavior && r.RevokedAtUtc == null && (r.EndsAtUtc == null || r.EndsAtUtc > now), ct);
            if (active is not null)
                return active.IdempotencyKey == request.IdempotencyKey
                    ? await ReplayAsync(active, ct)
                    : Failure("RESTRICTION_ALREADY_ACTIVE", "Hành vi này đã bị hạn chế. Hãy gỡ hạn chế hiện tại trước khi đặt lại.");
            await db.UserBehaviorRestrictions.Where(r => r.UserId == id && r.Behavior == behavior && r.ActiveSlot != null && r.EndsAtUtc <= now)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.ActiveSlot, (int?)null), ct);
            var row = new UserBehaviorRestriction { UserId = id, Behavior = behavior, Reason = reason, StartsAtUtc = now, EndsAtUtc = end, CreatedByAdminId = actor, IdempotencyKey = request.IdempotencyKey };
            db.UserBehaviorRestrictions.Add(row);
            try
            {
                await db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                await tx.RollbackAsync(ct);
                await tx.DisposeAsync();
                db.ChangeTracker.Clear();
                var concurrent = await db.UserBehaviorRestrictions.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == id && r.IdempotencyKey == request.IdempotencyKey, ct);
                if (concurrent is not null) return await ReplayAsync(concurrent, ct);
                if (await db.UserBehaviorRestrictions.AnyAsync(r => r.UserId == id && r.Behavior == behavior && r.ActiveSlot != null, ct))
                    return Failure("RESTRICTION_ALREADY_ACTIVE", "Hành vi này vừa được hạn chế. Hãy tải lại hồ sơ.");
                throw;
            }
            await audit.RecordAsync(actor, "USER_RESTRICTION_ADD", "User", id.ToString(),
                new { behavior = behavior.ToString(), reason, startsAtUtc = now, endsAtUtc = end }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            await tx.CommitAsync(ct);
            return Ok(await Project(db.UserBehaviorRestrictions.Where(r => r.Id == row.Id)).SingleAsync(ct));
        });

        async Task<IActionResult> ReplayAsync(UserBehaviorRestriction row, CancellationToken token) =>
            row.Behavior == behavior && row.Reason == reason && row.EndsAtUtc == end && row.CreatedByAdminId == actor
                ? Ok(await Project(db.UserBehaviorRestrictions.Where(r => r.Id == row.Id)).SingleAsync(token))
                : Failure("IDEMPOTENCY_CONFLICT", "Mã chống trùng đã được dùng cho nội dung khác.");
    }

    [HttpPost("{restrictionId:guid}/revoke")]
    [ProducesResponseType(typeof(RestrictionDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Revoke(Guid id, Guid restrictionId, [FromBody] RevokeRestrictionRequest request, CancellationToken ct)
    {
        string reason = request.Reason?.Trim() ?? "";
        if (reason.Length is < 5 or > 300) return Failure("REASON_REQUIRED", "Lý do phải có từ 5 đến 300 ký tự.", 400);
        if (request.IdempotencyKey == Guid.Empty) return Failure("MISSING_IDEMPOTENCY_KEY", "Thiếu mã chống thực hiện trùng.", 400);
        if (!await db.Users.AnyAsync(u => u.Id == id, ct)) return NotFound();
        var actor = User.GetUserId();
        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(ct);
            var row = await db.UserBehaviorRestrictions.AsNoTracking().FirstOrDefaultAsync(r => r.Id == restrictionId && r.UserId == id, ct);
            if (row is null) return NotFound();
            if (row.RevokeIdempotencyKey == request.IdempotencyKey) return await ReplayAsync(row);
            var sameKey = await db.UserBehaviorRestrictions.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == id && r.RevokeIdempotencyKey == request.IdempotencyKey, ct);
            if (sameKey is not null)
                return sameKey.Id == restrictionId
                    ? await ReplayAsync(sameKey)
                    : Failure("IDEMPOTENCY_CONFLICT", "Mã chống trùng đã được dùng cho nội dung khác.");
            var now = clock.UtcNow;
            int changed;
            try
            {
                changed = await db.UserBehaviorRestrictions.Where(r => r.Id == restrictionId && r.RevokedAtUtc == null && r.StartsAtUtc <= now && (r.EndsAtUtc == null || r.EndsAtUtc > now))
                    .ExecuteUpdateAsync(s => s.SetProperty(r => r.RevokedAtUtc, now).SetProperty(r => r.RevokedByAdminId, actor)
                        .SetProperty(r => r.RevokeReason, reason).SetProperty(r => r.RevokeIdempotencyKey, request.IdempotencyKey).SetProperty(r => r.ActiveSlot, (int?)null), ct);
            }
            catch (System.Data.Common.DbException)
            {
                await tx.RollbackAsync(ct);
                await tx.DisposeAsync();
                var concurrent = await db.UserBehaviorRestrictions.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == id && r.RevokeIdempotencyKey == request.IdempotencyKey, ct);
                if (concurrent is not null)
                    return concurrent.Id == restrictionId
                        ? await ReplayAsync(concurrent)
                        : Failure("IDEMPOTENCY_CONFLICT", "Mã chống trùng đã được dùng cho nội dung khác.");
                throw;
            }
            if (changed == 0)
            {
                var latest = await db.UserBehaviorRestrictions.AsNoTracking().SingleAsync(r => r.Id == restrictionId, ct);
                if (latest.RevokeIdempotencyKey == request.IdempotencyKey) return await ReplayAsync(latest);
                return Failure("RESTRICTION_NOT_ACTIVE", "Hạn chế này đã hết hạn hoặc đã được gỡ.");
            }
            await audit.RecordAsync(actor, "USER_RESTRICTION_REVOKE", "User", id.ToString(),
                new { behavior = row.Behavior.ToString(), reason, startsAtUtc = row.StartsAtUtc, endsAtUtc = row.EndsAtUtc, revokedAtUtc = now }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
            await tx.CommitAsync(ct);
            return Ok(await Project(db.UserBehaviorRestrictions.Where(r => r.Id == restrictionId)).SingleAsync(ct));
        });

        async Task<IActionResult> ReplayAsync(UserBehaviorRestriction row) => row.RevokeReason == reason && row.RevokedByAdminId == actor
            ? Ok(await Project(db.UserBehaviorRestrictions.Where(r => r.Id == restrictionId)).SingleAsync(ct))
            : Failure("IDEMPOTENCY_CONFLICT", "Mã chống trùng đã được dùng cho nội dung khác.");
    }

    private IQueryable<RestrictionDto> Project(IQueryable<UserBehaviorRestriction> query)
    {
        var now = clock.UtcNow;
        return query.Select(r => new RestrictionDto(r.Id, r.Behavior.ToString(), r.Reason, r.StartsAtUtc, r.EndsAtUtc,
            r.CreatedByAdminId, db.Users.Where(u => u.Id == r.CreatedByAdminId).Select(u => u.DisplayName).FirstOrDefault() ?? "",
            r.RevokedAtUtc, r.RevokedByAdminId, db.Users.Where(u => u.Id == r.RevokedByAdminId).Select(u => u.DisplayName).FirstOrDefault(), r.RevokeReason,
            r.RevokedAtUtc != null ? "revoked" : r.EndsAtUtc <= now ? "expired" : "active"));
    }

    private ObjectResult Failure(string code, string message, int status = 409) => Problem(title: code, detail: message, statusCode: status);
}
