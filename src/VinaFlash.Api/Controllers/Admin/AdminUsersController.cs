using System.Text.Json;
using FluentValidation;
using VinaFlash.Domain.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/users")]
public sealed class AdminUsersController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly UserManager<AppUser> _userManager;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpdateUserRoleRequest> _roleValidator;
    private readonly IStreakService _streakService;
    private readonly IAccountStatusService _accountStatus;

    public AdminUsersController(
        AppDbContext db,
        UserManager<AppUser> userManager,
        IAuditLogService audit,
        IDateTimeProvider clock,
        IValidator<UpdateUserRoleRequest> roleValidator,
        IStreakService streakService,
        IAccountStatusService accountStatus)
    {
        _db = db;
        _userManager = userManager;
        _audit = audit;
        _clock = clock;
        _roleValidator = roleValidator;
        _streakService = streakService;
        _accountStatus = accountStatus;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<AdminUserListItemDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetUsers(
        [FromQuery] string? search,
        [FromQuery] string? role,
        [FromQuery] bool? isLocked,
        [FromQuery] string? sort = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.Users.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            var kw = search.Trim().ToLower();
            query = query.Where(u =>
                (u.Email != null && u.Email.ToLower().Contains(kw)) ||
                u.DisplayName.ToLower().Contains(kw) ||
                _db.UserProfileCustomizations.Any(p => p.UserId == u.Id && p.Username.ToLower().Contains(kw)));
        }

        if (isLocked.HasValue)
        {
            // Khóa có thời hạn nằm ở LockoutEnd. Lọc giờ ở đây vì SQLite khi test không so được DateTimeOffset; số dòng này rất ít
            var now = new DateTimeOffset(_clock.UtcNow);
            var timed = (await _db.Users.AsNoTracking().Where(u => u.LockoutEnd != null).Select(u => new { u.Id, u.LockoutEnd }).ToListAsync(ct))
                .Where(u => u.LockoutEnd > now).Select(u => u.Id).ToList();
            query = isLocked.Value
                ? query.Where(u => u.IsLocked || timed.Contains(u.Id))
                : query.Where(u => !u.IsLocked && !timed.Contains(u.Id));
        }

        if (!string.IsNullOrWhiteSpace(role))
        {
            var roleId = await _db.Roles
                .AsNoTracking()
                .Where(r => r.Name == role)
                .Select(r => r.Id)
                .FirstOrDefaultAsync(ct);

            if (roleId == Guid.Empty)
            {
                return Ok(new PagedResult<AdminUserListItemDto>([], page, pageSize, 0, 0));
            }

            var userIdsInRole = _db.UserRoles
                .AsNoTracking()
                .Where(ur => ur.RoleId == roleId)
                .Select(ur => ur.UserId);

            query = query.Where(u => userIdsInRole.Contains(u.Id));
        }

        int totalCount = await query.CountAsync(ct);
        var users = await Sorted(query, sort)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var userIds = users.Select(u => u.Id).ToList();

        var statsMap = await _db.UserProfileStats
            .AsNoTracking()
            .Where(s => userIds.Contains(s.UserId))
            .ToDictionaryAsync(s => s.UserId, ct);

        var rolePairs = await (
            from ur in _db.UserRoles.AsNoTracking()
            join r in _db.Roles.AsNoTracking() on ur.RoleId equals r.Id
            where userIds.Contains(ur.UserId) && r.Name != null
            select new { ur.UserId, RoleName = r.Name! }
        ).ToListAsync(ct);

        var rolesByUser = rolePairs
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)g.Select(x => x.RoleName).ToList());

        var streaks = await _streakService.GetEffectiveManyAsync(statsMap.Values.ToList(), ct);
        var items = users.Select(u =>
        {
            statsMap.TryGetValue(u.Id, out var s);
            return new AdminUserListItemDto(
                u.Id,
                u.Email ?? string.Empty,
                u.DisplayName,
                rolesByUser.GetValueOrDefault(u.Id, Array.Empty<string>()),
                u.IsLockedNow(_clock.UtcNow),
                s?.TotalXp ?? 0,
                streaks.GetValueOrDefault(u.Id),
                u.CreatedAt,
                u.LastActiveAt);
        }).ToList();

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResult<AdminUserListItemDto>(items, page, pageSize, totalCount, totalPages));
    }

    /// <summary>Dấu trừ phía trước là xếp ngược. Người chưa có số liệu luôn đứng cuối. Mã tài khoản giữ cho trang sau không lặp người của trang trước.</summary>
    private IQueryable<AppUser> Sorted(IQueryable<AppUser> users, string? sort) => sort switch
    {
        "name" => users.OrderBy(u => u.DisplayName).ThenBy(u => u.Id),
        "-name" => users.OrderByDescending(u => u.DisplayName).ThenBy(u => u.Id),
        "xp" => users.OrderBy(u => _db.UserProfileStats.Where(s => s.UserId == u.Id).Select(s => s.TotalXp).FirstOrDefault()).ThenBy(u => u.Id),
        "-xp" => users.OrderByDescending(u => _db.UserProfileStats.Where(s => s.UserId == u.Id).Select(s => s.TotalXp).FirstOrDefault()).ThenBy(u => u.Id),
        "active" => users.OrderBy(u => u.LastActiveAt == null).ThenBy(u => u.LastActiveAt).ThenBy(u => u.Id),
        "-active" => users.OrderBy(u => u.LastActiveAt == null).ThenByDescending(u => u.LastActiveAt).ThenBy(u => u.Id),
        _ => users.OrderByDescending(u => u.CreatedAt).ThenBy(u => u.Id)
    };

    private static string? Clean(string? reason) => reason?.Trim() is { Length: > 0 } text ? text[..Math.Min(text.Length, 300)] : null;

    /// <summary>Ứng dụng quản trị cũ gọi không kèm nội dung nên thân yêu cầu được phép trống.</summary>
    public sealed record ReasonRequest(string? Reason);

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(AdminUserDetailDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetUserDetail(Guid id, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        var roles = (await _userManager.GetRolesAsync(user)).ToList();
        var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == id, ct);

        int completedLessons = await _db.LessonAttempts.AsNoTracking()
            .Where(a => a.UserId == id && a.IsPassed)
            .Select(a => a.LessonId).Distinct().CountAsync(ct);

        int decksCount = await _db.Decks.AsNoTracking().CountAsync(d => d.UserId == id, ct);
        int cardsCount = await _db.Cards.AsNoTracking().CountAsync(c => c.Deck != null && c.Deck.UserId == id, ct);
        int reviewsCount = await _db.ReviewLogs.AsNoTracking().CountAsync(r => r.UserId == id, ct);

        var recentAttempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == id)
            .OrderByDescending(a => a.CompletedAt)
            .Take(10)
            .Select(a => new AdminUserRecentAttemptDto(
                a.Id,
                a.LessonId,
                a.Lesson != null ? a.Lesson.Title : "Bài học",
                a.CorrectCount,
                a.TotalQuestions,
                a.XpAwarded,
                a.IsPassed,
                a.CompletedAt))
            .ToListAsync(ct);

        return Ok(new AdminUserDetailDto(
            user.Id,
            user.Email ?? string.Empty,
            user.DisplayName,
            roles,
            user.IsLockedNow(_clock.UtcNow),
            user.CreatedAt,
            user.LastActiveAt,
            stats?.TotalXp ?? 0,
            await _streakService.GetEffectiveAsync(stats, ct),
            stats?.LongestStreak ?? 0,
            stats?.DailyGoalXp ?? 20,
            stats?.TimeZoneId ?? "Asia/Ho_Chi_Minh",
            completedLessons,
            decksCount,
            cardsCount,
            reviewsCount,
            recentAttempts));
    }

    [HttpPost("{id:guid}/lock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> LockUser(Guid id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] ReasonRequest? request, CancellationToken ct)
    {
        var actorId = User.GetUserId();
        if (id == actorId)
        {
            return Problem(title: "CANNOT_LOCK_SELF", detail: "Admin không thể tự khóa tài khoản của chính mình.", statusCode: StatusCodes.Status400BadRequest);
        }

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        if (await _userManager.IsInRoleAsync(user, AppRoles.Admin))
        {
            var admins = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
            int otherActiveAdmins = admins.Count(a => a.Id != id && !a.IsLockedNow(_clock.UtcNow));
            if (otherActiveAdmins == 0)
            {
                return Problem(title: "LAST_ADMIN_PROTECTED", detail: "Không thể khóa tài khoản Admin hoạt động cuối cùng.", statusCode: StatusCodes.Status400BadRequest);
            }
        }

        var now = _clock.UtcNow;
        user.IsLocked = true;
        user.LockReason = Clean(request?.Reason);
        user.ConcurrencyStamp = Guid.NewGuid().ToString();

        // Thu hồi toàn bộ refresh token đang hoạt động
        var activeTokens = await _db.RefreshTokens
            .Where(rt => rt.UserId == id && rt.RevokedAt == null)
            .ToListAsync(ct);
        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(id);
        await _audit.RecordAsync(actorId, "USER_LOCK", "User", id.ToString(), new { email = user.Email, revokedTokens = activeTokens.Count, reason = Clean(request?.Reason) }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    public sealed record TimedLockRequest(string Reason, Guid IdempotencyKey, int? LockDays = null, DateTimeOffset? EndsAtUtc = null);
    public sealed record RevokeTimedLockRequest(string Reason, Guid IdempotencyKey);

    [HttpPost("{id:guid}/lock-until")]
    public Task<IActionResult> LockUntil(Guid id, [FromBody] TimedLockRequest request, CancellationToken ct) =>
        ChangeTimedLock(id, request, false, ct);

    [HttpPost("{id:guid}/lock-until/revoke")]
    public Task<IActionResult> RevokeTimedLock(Guid id, [FromBody] RevokeTimedLockRequest request, CancellationToken ct) =>
        ChangeTimedLock(id, new TimedLockRequest(request.Reason, request.IdempotencyKey), true, ct);

    private async Task<IActionResult> ChangeTimedLock(Guid id, TimedLockRequest request, bool revoke, CancellationToken ct)
    {
        var actor = User.GetUserId();
        var reason = request.Reason?.Trim() ?? "";
        if (reason.Length is < 5 or > 300 || request.IdempotencyKey == Guid.Empty)
            return Problem(title: "INVALID_ACCOUNT_LOCK", detail: "Cần lý do từ 5 đến 300 ký tự và mã thao tác hợp lệ.", statusCode: 400);
        if (!revoke && ((request.LockDays is null) == (request.EndsAtUtc is null) || request.LockDays is not null and not (1 or 7 or 30)))
            return Problem(title: "INVALID_ACCOUNT_LOCK_EXPIRY", detail: "Chọn 1, 7, 30 ngày hoặc một thời điểm trong tương lai.", statusCode: 400);
        if (!revoke && id == actor)
            return Problem(title: "CANNOT_LOCK_SELF", detail: "Admin không thể tự khóa tài khoản của chính mình.", statusCode: 400);

        var action = revoke ? "USER_TIMED_UNLOCK" : "USER_TIMED_LOCK";
        var signature = JsonSerializer.Serialize(new { reason, request.LockDays, EndsAtUtc = request.EndsAtUtc?.ToUniversalTime() });
        async Task<IActionResult?> Replay()
        {
            var entry = await _db.AuditLogs.AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (entry is null) return null;
            if (entry.Action == action && entry.EntityType == "User" && entry.EntityId == id.ToString() && entry.ActorUserId == actor && entry.MetadataJson is not null)
            {
                using var metadata = JsonDocument.Parse(entry.MetadataJson);
                if (metadata.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature)
                {
                    _accountStatus.Invalidate(id);
                    return NoContent();
                }
            }
            return Problem(title: "ACCOUNT_LOCK_KEY_REUSED", detail: "Mã thao tác đã được dùng cho một yêu cầu khác. Hãy tải lại hồ sơ.", statusCode: 409);
        }

        return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
            if (user is null) return NotFound();
            var now = _clock.UtcNow;
            var end = request.EndsAtUtc?.ToUniversalTime() ?? (request.LockDays is { } days ? new DateTimeOffset(now).AddDays(days) : (DateTimeOffset?)null);
            if (!revoke)
            {
                if (await _userManager.IsInRoleAsync(user, AppRoles.Admin))
                    return Problem(title: "ACCOUNT_LOCK_ADMIN_PROTECTED", detail: "Hãy hạ quyền quản trị ở trang Người dùng trước khi khóa có thời hạn.", statusCode: 409);
                if (end <= now)
                    return Problem(title: "INVALID_ACCOUNT_LOCK_EXPIRY", detail: "Thời hạn phải ở tương lai.", statusCode: 400);
                if (user.IsLocked || user.LockoutEnd >= end)
                    return await Replay() ?? Problem(title: "ACCOUNT_LOCK_NOT_EXTENDED", detail: "Không thể rút ngắn khóa đang có. Hãy mở khóa trước nếu cần thay đổi.", statusCode: 409);
            }
            else if (user.IsLocked)
                return Problem(title: "ACCOUNT_LOCK_PERMANENT", detail: "Đây là khóa vô thời hạn. Dùng thao tác mở khóa tài khoản trong menu.", statusCode: 409);

            var before = new { isLocked = user.IsLockedNow(now), lockoutEnd = user.LockoutEnd, lockReason = user.LockReason };
            user.LockoutEnd = revoke ? null : end;
            user.LockReason = revoke ? null : reason;
            user.LockoutEnabled = true;
            user.ConcurrencyStamp = Guid.NewGuid().ToString();
            var tokens = revoke ? [] : await _db.RefreshTokens.Where(t => t.UserId == id && t.RevokedAt == null).ToListAsync(ct);
            foreach (var token in tokens) token.RevokedAt = now;
            // The audit primary key is the durable operation receipt; it commits with the lock and token revocations.
            _db.AuditLogs.Add(new AuditLog
            {
                Id = request.IdempotencyKey, ActorUserId = actor, Action = action, EntityType = "User", EntityId = id.ToString(),
                CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                MetadataJson = JsonSerializer.Serialize(new { request = signature, reason, days = request.LockDays, revokedTokens = tokens.Count,
                    before, after = new { isLocked = user.IsLockedNow(now), lockoutEnd = user.LockoutEnd, lockReason = user.LockReason } })
            });
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                _db.ChangeTracker.Clear();
                if (await Replay() is { } duplicate) return duplicate;
                if (ex is DbUpdateConcurrencyException)
                    return Problem(title: "ACCOUNT_LOCK_CHANGED", detail: "Tài khoản vừa thay đổi. Hãy tải lại hồ sơ trước khi thực hiện lại.", statusCode: 409);
                throw;
            }
            _accountStatus.Invalidate(id);
            return NoContent();
        });
    }

    [HttpPost("{id:guid}/unlock")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UnlockUser(Guid id, CancellationToken ct)
    {
        var actorId = User.GetUserId();
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();

        user.IsLocked = false;
        user.LockReason = null;
        user.LockoutEnd = null;
        user.ConcurrencyStamp = Guid.NewGuid().ToString();
        await _db.SaveChangesAsync(ct);
        _accountStatus.Invalidate(id);
        await _audit.RecordAsync(actorId, "USER_UNLOCK", "User", id.ToString(), new { email = user.Email }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpPut("{id:guid}/role")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateRole(Guid id, [FromBody] UpdateUserRoleRequest request, CancellationToken ct)
    {
        var validation = await _roleValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var actorId = User.GetUserId();
        var user = await _userManager.FindByIdAsync(id.ToString());
        if (user is null) return NotFound();

        bool currentlyAdmin = await _userManager.IsInRoleAsync(user, AppRoles.Admin);
        bool demotingAdmin = currentlyAdmin && request.Role != AppRoles.Admin;

        if (demotingAdmin && id == actorId)
        {
            return Problem(title: "CANNOT_SELF_DEMOTE", detail: "Admin không thể tự hạ quyền của chính mình.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (demotingAdmin)
        {
            var admins = await _userManager.GetUsersInRoleAsync(AppRoles.Admin);
            int otherActiveAdmins = admins.Count(a => a.Id != id && !a.IsLockedNow(_clock.UtcNow));
            if (otherActiveAdmins == 0)
            {
                return Problem(title: "LAST_ADMIN_PROTECTED", detail: "Không thể hạ quyền Admin cuối cùng của hệ thống.", statusCode: StatusCodes.Status400BadRequest);
            }
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        // Thêm quyền mới trước rồi mới bỏ quyền cũ: hỏng giữa chừng thì tài khoản vẫn còn quyền
        var changed = currentRoles.Contains(request.Role) ? IdentityResult.Success : await _userManager.AddToRoleAsync(user, request.Role);
        var old = currentRoles.Where(r => r != request.Role).ToList();
        if (changed.Succeeded && old.Count > 0) changed = await _userManager.RemoveFromRolesAsync(user, old);
        _accountStatus.Invalidate(id);
        if (!changed.Succeeded)
        {
            return Problem(title: "ROLE_CHANGE_FAILED", detail: "Chưa đổi được quyền. Bạn tải lại trang rồi thử lại nhé.", statusCode: StatusCodes.Status409Conflict);
        }

        await _audit.RecordAsync(actorId, "USER_ROLE_CHANGE", "User", id.ToString(), new { email = user.Email, previousRoles = currentRoles, newRole = request.Role, reason = Clean(request.Reason) }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    [HttpPost("{id:guid}/revoke-tokens")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> RevokeTokens(Guid id, CancellationToken ct)
    {
        var exists = await _db.Users.AnyAsync(u => u.Id == id, ct);
        if (!exists) return NotFound();

        var now = _clock.UtcNow;
        var activeTokens = await _db.RefreshTokens
            .Where(rt => rt.UserId == id && rt.RevokedAt == null)
            .ToListAsync(ct);

        foreach (var token in activeTokens)
        {
            token.RevokedAt = now;
        }

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "USER_REVOKE_TOKENS", "User", id.ToString(), new { revokedCount = activeTokens.Count }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return Ok(new { revokedCount = activeTokens.Count });
    }
}
