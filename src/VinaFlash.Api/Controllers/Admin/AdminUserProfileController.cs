using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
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
    public sealed record InventoryEntry(Guid Id, string Name, int Category, int Quantity, DateTime? ExpiresAtUtc, bool ShopItemActive);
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
    public Task<IActionResult> Inventory(Guid id, int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        var query = from owned in _db.UserInventoryItems.AsNoTracking()
                    where owned.UserId == id && !owned.IsDeleted && owned.Quantity > 0
                    join item in _db.ShopItems.AsNoTracking().IgnoreQueryFilters() on owned.ShopItemId equals item.Id into items
                    from item in items.DefaultIfEmpty()
                    orderby owned.CreatedAt descending, owned.Id descending
                    select new InventoryEntry(owned.Id, item == null ? "" : item.Name, item == null ? -1 : (int)item.Category,
                        owned.Quantity, owned.ExpiresAtUtc, item != null && !item.IsDeleted && item.IsActive);
        return PageAsync(id, query, page, pageSize, ct);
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
