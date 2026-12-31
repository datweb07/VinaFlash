using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Route("api/admin/users/{id:guid}/profile")]
[Authorize(Roles = AppRoles.Admin)]
public sealed class AdminUserProfileController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IEntitlementService _entitlements;
    private readonly IEnergyService _energy;
    private readonly IDateTimeProvider _clock;

    public AdminUserProfileController(AppDbContext db, IEntitlementService entitlements, IEnergyService energy, IDateTimeProvider clock)
    {
        _db = db;
        _entitlements = entitlements;
        _energy = energy;
        _clock = clock;
    }

    public sealed record WalletSnapshot(int Coins, int Gems);
    public sealed record EnergySnapshot(int Balance, DateOnly RefilledOn, DateTime? WelcomeUntilUtc);
    public sealed record ProfileSnapshot(string Username, string? LockReason, DateTimeOffset? LockoutEnd,
        WalletSnapshot? Wallet, Entitlements Plan, EnergyRules EnergyRules, EnergySnapshot? Energy, DateTime ServerUtc,
        bool IsLocked, bool IsPermanentlyLocked);
    public sealed record WalletEntry(Guid Id, int Currency, int Amount, int BalanceAfter, string Reason, string? Note, DateTime CreatedAt);
    public sealed record EnergyEntry(Guid Id, int Amount, int BalanceAfter, string Reason, string? Note, DateTime CreatedAt);
    public sealed record Period(Guid Id, int Tier, int Source, DateTime StartsAtUtc, DateTime EndsAtUtc, DateTime? RevokedAtUtc, string? Note);
    public sealed record InventoryEntry(Guid Id, Guid ShopItemId, string Code, string Name, int Category, int Quantity,
        DateTime? ExpiresAtUtc, bool ShopItemActive, bool ShopItemDeleted, bool IsDeleted, int? MaxOwnedQuantity, string Version, DateTime ServerUtc);
    public sealed record InventoryChangeRequest(Guid ShopItemId, int Quantity, string ExpiryMode, DateTimeOffset? ExpiresAtUtc,
        string Reason, Guid IdempotencyKey, string? Version);
    public sealed record LearningEntry(Guid Id, Guid LessonId, string LessonTitle, int CorrectCount, int TotalQuestions,
        int XpAwarded, bool IsPassed, int DurationSeconds, DateTime CompletedAt);
    public sealed record ActivityEntry(Guid Id, DateOnly Date, int XpEarned, int LessonsCompleted, int CardsReviewed);
    public sealed record ReportEntry(Guid Id, Guid ReporterUserId, string ReporterName, Guid ReportedUserId, string ReportedName,
        string Reason, string? Details, string Status, DateTime CreatedAt, DateTime? ReviewedAtUtc);
    public sealed record AiReportEntry(Guid Id, string Source, string Reason, string AiText, string? AskedText,
        string Status, DateTime CreatedAt, DateTime? ReviewedAtUtc);
    public sealed record NotificationEntry(Guid Id, string Category, string Title, string Body, bool WasDeliveredPush,
        DateTime SentAtUtc, DateTime? ReadAtUtc);
    public sealed record AuditEntry(Guid Id, Guid ActorUserId, string ActorName, string Action, string EntityType,
        string? MetadataJson, DateTime CreatedAt);

    [HttpGet]
    [ProducesResponseType(typeof(ProfileSnapshot), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id, ct);
        if (user is null) return NotFound();
        var wallet = await _db.Wallets.AsNoTracking().Where(w => w.UserId == id)
            .Select(w => new WalletSnapshot(w.Coins, w.Gems)).FirstOrDefaultAsync(ct);
        var account = await _db.EnergyAccounts.AsNoTracking().Where(a => a.UserId == id)
            .Select(a => new EnergySnapshot(a.Balance, a.RefilledOn, a.WelcomeUntilUtc)).FirstOrDefaultAsync(ct);
        var username = await _db.UserProfileCustomizations.AsNoTracking().Where(p => p.UserId == id)
            .Select(p => p.Username).FirstOrDefaultAsync(ct) ?? "";
        // Reading an admin profile must not initialize accounts or write a daily refill.
        var now = _clock.UtcNow;
        var locked = user.IsLockedNow(now);
        return Ok(new ProfileSnapshot(username, locked ? user.LockReason : null, !user.IsLocked && locked ? user.LockoutEnd : null, wallet,
            await _entitlements.GetAsync(id, ct), await _energy.GetRulesAsync(ct), account, now, locked, user.IsLocked));
    }

    [HttpGet("wallet-transactions")]
    [ProducesResponseType(typeof(PagedResult<WalletEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> WalletTransactions(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.WalletTransactions.AsNoTracking().Where(t => t.UserId == id)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new WalletEntry(t.Id, (int)t.Currency, t.Amount, t.BalanceAfter, t.Reason.ToString(), t.Note, t.CreatedAt)), page, pageSize, ct);

    [HttpGet("energy-transactions")]
    [ProducesResponseType(typeof(PagedResult<EnergyEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> EnergyTransactions(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.EnergyTransactions.AsNoTracking().Where(t => t.UserId == id)
            .OrderByDescending(t => t.CreatedAt).ThenByDescending(t => t.Id)
            .Select(t => new EnergyEntry(t.Id, t.Amount, t.BalanceAfter, t.Reason.ToString(), t.Note, t.CreatedAt)), page, pageSize, ct);

    [HttpGet("plan-periods")]
    [ProducesResponseType(typeof(PagedResult<Period>), StatusCodes.Status200OK)]
    public Task<IActionResult> PlanPeriods(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.PlanPeriods.AsNoTracking().Where(p => p.UserId == id)
            .OrderByDescending(p => p.StartsAtUtc).ThenByDescending(p => p.Id)
            .Select(p => new Period(p.Id, (int)p.Tier, (int)p.Source, p.StartsAtUtc, p.EndsAtUtc, p.RevokedAtUtc, p.Note)), page, pageSize, ct);

    [HttpGet("inventory")]
    [ProducesResponseType(typeof(PagedResult<InventoryEntry>), StatusCodes.Status200OK)]
    public async Task<IActionResult> Inventory(Guid id, int page = 1, int pageSize = 20, string status = "owned", string? search = null, CancellationToken ct = default)
    {
        if (status is not ("owned" or "all" or "available" or "expired" or "empty")) return BadRequest();
        var now = _clock.UtcNow;
        var rows = from owned in _db.UserInventoryItems.AsNoTracking().IgnoreQueryFilters()
                   where owned.UserId == id
                   join item in _db.ShopItems.AsNoTracking().IgnoreQueryFilters() on owned.ShopItemId equals item.Id into items
                   from item in items.DefaultIfEmpty()
                   select new { Owned = owned, Item = item };
        rows = status switch
        {
            "owned" => rows.Where(r => !r.Owned.IsDeleted && r.Owned.Quantity > 0),
            "available" => rows.Where(r => !r.Owned.IsDeleted && r.Owned.Quantity > 0 &&
                (r.Owned.ExpiresAtUtc == null || r.Owned.ExpiresAtUtc > now) && r.Item != null && !r.Item.IsDeleted),
            "expired" => rows.Where(r => !r.Owned.IsDeleted && r.Owned.Quantity > 0 && r.Owned.ExpiresAtUtc <= now),
            "empty" => rows.Where(r => r.Owned.IsDeleted || r.Owned.Quantity <= 0),
            _ => rows
        };
        var term = search?.Trim().ToLowerInvariant() ?? "";
        if (term.Length > 100) return BadRequest();
        if (term.Length > 0) rows = rows.Where(r => r.Item != null && (r.Item.Name.ToLower().Contains(term) || r.Item.Code.ToLower().Contains(term)));
        if (!await _db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await rows.CountAsync(ct);
        var result = await rows.OrderByDescending(r => r.Owned.UpdatedAt).ThenByDescending(r => r.Owned.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<InventoryEntry>(result.Select(r => new InventoryEntry(r.Owned.Id, r.Owned.ShopItemId,
            r.Item?.Code ?? "", r.Item?.Name ?? "", r.Item is null ? -1 : (int)r.Item.Category, r.Owned.Quantity, r.Owned.ExpiresAtUtc,
            r.Item is { IsDeleted: false, IsActive: true }, r.Item is null || r.Item.IsDeleted, r.Owned.IsDeleted,
            r.Item?.MaxOwnedQuantity, InventoryVersion(r.Owned), now)).ToList(), page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPost("inventory/grant")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> GrantInventory(Guid id, InventoryChangeRequest request, CancellationToken ct) =>
        ChangeInventory(id, null, request, "USER_INVENTORY_GRANT", ct);

    [HttpPut("inventory/{inventoryId:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> UpdateInventory(Guid id, Guid inventoryId, InventoryChangeRequest request, CancellationToken ct) =>
        ChangeInventory(id, inventoryId, request, "USER_INVENTORY_UPDATE", ct);

    [HttpPost("inventory/{inventoryId:guid}/revoke")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> RevokeInventory(Guid id, Guid inventoryId, InventoryChangeRequest request, CancellationToken ct) =>
        ChangeInventory(id, inventoryId, request, "USER_INVENTORY_REVOKE", ct);

    private static string InventoryVersion(UserInventoryItem item) =>
        $"{item.Quantity}:{item.ExpiresAtUtc?.Ticks}:{item.UpdatedAt.Ticks}:{item.IsDeleted}";

    private async Task<IActionResult> ChangeInventory(Guid id, Guid? inventoryId, InventoryChangeRequest request, string action, CancellationToken ct)
    {
        var grant = action == "USER_INVENTORY_GRANT";
        var revoke = action == "USER_INVENTORY_REVOKE";
        var actor = User.GetUserId();
        var reason = request.Reason?.Trim() ?? "";
        var mode = request.ExpiryMode;
        if (request.IdempotencyKey == Guid.Empty || reason.Length is < 5 or > 300 || request.ShopItemId == Guid.Empty ||
            request.Quantity is < 0 or > 1_000_000 || (grant && request.Quantity == 0) ||
            (!grant && string.IsNullOrEmpty(request.Version)) || (revoke && (request.Quantity != 0 || mode != "keep")) ||
            mode is not ("keep" or "none" or "custom" or "catalog") || (!grant && mode == "catalog") ||
            ((mode == "custom") != (request.ExpiresAtUtc is not null)))
            return Problem(title: "INVALID_INVENTORY_CHANGE", detail: "Kiểm tra vật phẩm, số lượng, thời hạn, lý do và mã thao tác.", statusCode: 400);
        var end = request.ExpiresAtUtc?.UtcDateTime;
        var signature = JsonSerializer.Serialize(new { inventoryId, request.ShopItemId, request.Quantity, mode, end, reason, request.Version });
        async Task<IActionResult?> Replay()
        {
            var audit = await _db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.Action == action && audit.EntityType == "User" && audit.EntityId == id.ToString() && audit.ActorUserId == actor && audit.MetadataJson is not null)
            {
                using var metadata = JsonDocument.Parse(audit.MetadataJson);
                if (metadata.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature) return NoContent();
            }
            return Problem(title: "INVENTORY_KEY_REUSED", detail: "Mã thao tác đã được dùng cho yêu cầu khác.", statusCode: 409);
        }
        IActionResult Changed() => Problem(title: "INVENTORY_CHANGED", detail: "Kho đồ vừa thay đổi. Tải lại và kiểm tra trước khi thao tác tiếp.", statusCode: 409);

        return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            if (!await _db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
            var now = _clock.UtcNow;
            if (end <= now) return Problem(title: "INVALID_INVENTORY_EXPIRY", detail: "Thời hạn mới phải ở tương lai.", statusCode: 400);
            var item = await _db.ShopItems.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(i => i.Id == request.ShopItemId, ct);
            if (item is null || (item.IsDeleted && !revoke)) return Problem(title: "INVENTORY_ITEM_UNAVAILABLE", detail: "Vật phẩm đã bị xóa. Chỉ có thể thu hồi đồ đã sở hữu.", statusCode: 400);
            var owned = await _db.UserInventoryItems.IgnoreQueryFilters().FirstOrDefaultAsync(u => u.UserId == id && u.ShopItemId == item.Id, ct);
            if (!grant && (owned is null || owned.Id != inventoryId)) return NotFound();
            if (!grant && InventoryVersion(owned!) != request.Version) return await Replay() ?? Changed();
            var before = new { quantity = owned?.Quantity ?? 0, expiresAtUtc = owned?.ExpiresAtUtc, isDeleted = owned?.IsDeleted ?? false };
            var available = owned is { IsDeleted: false, Quantity: > 0 } && (owned.ExpiresAtUtc is null || owned.ExpiresAtUtc > now);
            int quantity = grant ? (available ? owned!.Quantity : 0) + request.Quantity : request.Quantity;
            var expiry = mode switch
            {
                "none" => null,
                "custom" => end,
                "catalog" when item.DurationMinutes is { } minutes => (available && owned!.ExpiresAtUtc > now ? owned.ExpiresAtUtc.Value : now).AddMinutes((double)minutes * request.Quantity),
                "catalog" => available ? owned!.ExpiresAtUtc : null,
                _ => owned?.ExpiresAtUtc
            };
            if (quantity > 1_000_000 || (item.MaxOwnedQuantity is { } max && quantity > max &&
                (grant || quantity > before.quantity || (!available && (expiry is null || expiry > now)))))
                return await Replay() ?? Problem(title: "INVENTORY_LIMIT_REACHED", detail: "Số lượng vượt giới hạn sở hữu của vật phẩm.", statusCode: 400);
            if (grant && expiry <= now) return await Replay() ?? Problem(title: "INVALID_INVENTORY_EXPIRY", detail: "Không thể cấp đồ với thời hạn đã hết. Hãy chọn thời hạn mới.", statusCode: 400);
            if (!grant && before.quantity == quantity && before.expiresAtUtc == expiry && !before.isDeleted)
                return await Replay() ?? Problem(title: "INVENTORY_UNCHANGED", detail: "Chưa có thay đổi số lượng hoặc thời hạn.", statusCode: 400);
            if (owned is null)
            {
                owned = new UserInventoryItem { UserId = id, ShopItemId = item.Id, CreatedAt = now };
                _db.UserInventoryItems.Add(owned);
            }
            owned.Quantity = quantity;
            owned.ExpiresAtUtc = expiry;
            owned.IsDeleted = false;
            owned.MarkUpdated(now);
            _db.AuditLogs.Add(new AuditLog
            {
                Id = request.IdempotencyKey, ActorUserId = actor, Action = action, EntityType = "User", EntityId = id.ToString(),
                CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                MetadataJson = JsonSerializer.Serialize(new { request = signature, reason, name = item.Name, code = item.Code, shopItemId = item.Id,
                    inventoryId = owned.Id, before, after = new { quantity = owned.Quantity, expiresAtUtc = owned.ExpiresAtUtc, isDeleted = owned.IsDeleted } })
            });
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex)
            {
                _db.ChangeTracker.Clear();
                if (await Replay() is { } duplicate) return duplicate;
                if (ex is DbUpdateConcurrencyException || (ex.Entries.Any(entry => entry.Entity is UserInventoryItem) &&
                    (ex.InnerException is Npgsql.PostgresException { SqlState: "23505" } ||
                     ex.InnerException?.Message.Contains("UNIQUE constraint failed: user_inventory_items.", StringComparison.Ordinal) == true))) return Changed();
                throw;
            }
            return NoContent();
        });
    }

    [HttpGet("learning")]
    [ProducesResponseType(typeof(PagedResult<LearningEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> Learning(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = from attempt in _db.LessonAttempts.AsNoTracking()
                    where attempt.UserId == id && !attempt.IsDeleted
                    join lesson in _db.Lessons.AsNoTracking().IgnoreQueryFilters() on attempt.LessonId equals lesson.Id into lessons
                    from lesson in lessons.DefaultIfEmpty()
                    orderby attempt.CompletedAt descending, attempt.Id descending
                    select new LearningEntry(attempt.Id, attempt.LessonId, lesson == null ? "" : lesson.Title,
                        attempt.CorrectCount, attempt.TotalQuestions, attempt.XpAwarded, attempt.IsPassed, attempt.DurationSeconds, attempt.CompletedAt);
        return PageAsync(id, query, page, pageSize, ct);
    }

    [HttpGet("activity")]
    [ProducesResponseType(typeof(PagedResult<ActivityEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> Activity(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.DailyActivities.AsNoTracking().Where(a => a.UserId == id)
            .OrderByDescending(a => a.ActivityDateLocal).ThenByDescending(a => a.Id)
            .Select(a => new ActivityEntry(a.Id, a.ActivityDateLocal, a.XpEarned, a.LessonsCompleted, a.CardsReviewed)), page, pageSize, ct);

    [HttpGet("reports")]
    [ProducesResponseType(typeof(PagedResult<ReportEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> Reports(Guid id, string direction = "received", int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (direction is not ("received" or "sent")) return Task.FromResult<IActionResult>(BadRequest());
        var query = from report in _db.UserReports.AsNoTracking()
                    where direction == "sent" ? report.ReporterUserId == id : report.ReportedUserId == id
                    join reporter in _db.Users.AsNoTracking() on report.ReporterUserId equals reporter.Id into reporters
                    from reporter in reporters.DefaultIfEmpty()
                    join reported in _db.Users.AsNoTracking() on report.ReportedUserId equals reported.Id into reportedUsers
                    from reported in reportedUsers.DefaultIfEmpty()
                    orderby report.CreatedAt descending, report.Id descending
                    select new ReportEntry(report.Id, report.ReporterUserId, reporter == null ? "" : reporter.DisplayName,
                        report.ReportedUserId, reported == null ? "" : reported.DisplayName, report.Reason.ToString(), report.Details,
                        report.Status.ToString(), report.CreatedAt, report.ReviewedAtUtc);
        return PageAsync(id, query, page, pageSize, ct);
    }

    [HttpGet("ai-reports")]
    [ProducesResponseType(typeof(PagedResult<AiReportEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> AiReports(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.AiReports.AsNoTracking().Where(r => r.UserId == id)
            .OrderByDescending(r => r.CreatedAt).ThenByDescending(r => r.Id)
            .Select(r => new AiReportEntry(r.Id, r.Source.ToString(), r.Reason.ToString(), r.AiText, r.AskedText,
                r.Status.ToString(), r.CreatedAt, r.ReviewedAtUtc)), page, pageSize, ct);

    [HttpGet("notifications")]
    [ProducesResponseType(typeof(PagedResult<NotificationEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> Notifications(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default) =>
        PageAsync(id, _db.NotificationLogs.AsNoTracking().Where(n => n.UserId == id)
            .OrderByDescending(n => n.SentAtUtc).ThenByDescending(n => n.Id)
            .Select(n => new NotificationEntry(n.Id, n.Category.ToString(), n.Title, n.Body, n.WasDeliveredPush,
                n.SentAtUtc, n.ReadAtUtc)), page, pageSize, ct);

    [HttpGet("audit")]
    [ProducesResponseType(typeof(PagedResult<AuditEntry>), StatusCodes.Status200OK)]
    public Task<IActionResult> Audit(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var target = id.ToString();
        // Related records may be soft-deleted; their historical ownership still identifies the subject.
        var reports = _db.UserReports.IgnoreQueryFilters().Where(r => r.ReportedUserId == id).Select(r => r.Id.ToString().ToLower());
        var aiReports = _db.AiReports.IgnoreQueryFilters().Where(r => r.UserId == id).Select(r => r.Id.ToString().ToLower());
        var activities = _db.ActivityEvents.IgnoreQueryFilters().Where(e => e.UserId == id).Select(e => e.Id.ToString().ToLower());
        var anomalies = _db.XpAnomalyFlags.IgnoreQueryFilters().Where(f => f.UserId == id).Select(f => f.Id.ToString().ToLower());
        var orders = _db.PaymentOrders.IgnoreQueryFilters().Where(o => o.UserId == id).Select(o => o.Id.ToString().ToLower());
        var events = from e in _db.PaymentEvents.IgnoreQueryFilters()
                     join o in _db.PaymentOrders.IgnoreQueryFilters() on e.OrderId equals o.Id
                     where o.UserId == id
                     select e.Id.ToString().ToLower();
        var logs = _db.AuditLogs.AsNoTracking().Where(a => !a.IsDeleted && (
            ((a.EntityType == "User" || a.EntityType == "AppUser" || a.EntityType == "Wallet" || a.EntityType == "UserProfileStats") && a.EntityId == target)
            || (a.EntityType == "UserReport" && reports.Contains(a.EntityId!))
            || (a.EntityType == "AiReport" && aiReports.Contains(a.EntityId!))
            || (a.EntityType == "ActivityEvent" && activities.Contains(a.EntityId!))
            || (a.EntityType == "XpAnomalyFlag" && anomalies.Contains(a.EntityId!))
            || (a.EntityType == "PaymentOrder" && orders.Contains(a.EntityId!))
            || (a.EntityType == "PaymentEvent" && events.Contains(a.EntityId!))));
        var query = from log in logs
                    join actor in _db.Users.AsNoTracking() on log.ActorUserId equals actor.Id into actors
                    from actor in actors.DefaultIfEmpty()
                    orderby log.CreatedAt descending, log.Id descending
                    select new AuditEntry(log.Id, log.ActorUserId, actor == null ? "" : actor.DisplayName,
                        log.Action, log.EntityType, log.MetadataJson, log.CreatedAt);
        return PageAsync(id, query, page, pageSize, ct);
    }

    private async Task<IActionResult> PageAsync<T>(Guid id, IQueryable<T> query, int page, int pageSize, CancellationToken ct)
    {
        if (!await _db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();
        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        int total = await query.CountAsync(ct);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<T>(rows, page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }
}
