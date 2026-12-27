using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

/// <summary>Cấu hình năng lượng và gói, người đang có gói, và số liệu để biết luật có quá gắt không.</summary>
[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/plans")]
public sealed class AdminPlansController : ControllerBase
{
    private const int MinReason = 5;
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly AppDbContext _db;
    private readonly IPlanService _plans;
    private readonly IEnergyService _energy;
    private readonly IEntitlementService _entitlements;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IFeatureService _features;

    public AdminPlansController(AppDbContext db, IPlanService plans, IEnergyService energy, IEntitlementService entitlements, IAuditLogService audit, IDateTimeProvider clock,
        IFeatureService features)
    {
        _db = db;
        _plans = plans;
        _energy = energy;
        _entitlements = entitlements;
        _audit = audit;
        _clock = clock;
        _features = features;
    }

    public sealed record PlanSettings(EnergyRules Energy, PlanRules Plans, bool ProOnSale, bool MaxOnSale, string? MaxBlockedReason);
    public sealed record SaveEnergyRequest(EnergyRules Rules, string Reason);
    public sealed record SavePlansRequest(PlanRules Rules, string Reason);

    [HttpGet("settings")]
    [ProducesResponseType(typeof(PlanSettings), StatusCodes.Status200OK)]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        var rules = await _entitlements.GetRulesAsync(ct);
        bool pro = await _plans.IsSellableAsync(PlanTier.Pro, ct), max = await _plans.IsSellableAsync(PlanTier.Max, ct);
        string? blocked = !rules.SellMax || max ? null : pro || !rules.SellPro
            ? "Max chưa bán được: AI chưa cấu hình, đang tắt hoặc đang lỗi, hoặc thanh toán đang đóng."
            : "Thanh toán đang đóng nên chưa bán được gói nào.";
        return Ok(new PlanSettings(await _energy.GetRulesAsync(ct), rules, pro, max, blocked));
    }

    [HttpPut("settings/energy")]
    [ProducesResponseType(typeof(EnergyRules), StatusCodes.Status200OK)]
    public async Task<IActionResult> SaveEnergy([FromBody] SaveEnergyRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var before = await _energy.GetRulesAsync(ct);
        var safe = request.Rules.Safe();
        await SaveSettingAsync(EnergyRules.SettingKey, JsonSerializer.Serialize(safe, Json), "Luật năng lượng", ct);
        if (before.Enabled != safe.Enabled) await _features.ForgetScheduleAsync(FeatureCodes.Energy, ct);
        await AuditAsync("ENERGY_RULES_UPDATE", "AppSetting", null, new { before, after = safe, request.Reason }, ct);
        return Ok(safe);
    }

    [HttpPut("settings/plans")]
    [ProducesResponseType(typeof(PlanRules), StatusCodes.Status200OK)]
    public async Task<IActionResult> SavePlans([FromBody] SavePlansRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var before = await _entitlements.GetRulesAsync(ct);
        var safe = request.Rules.Safe();
        await SaveSettingAsync(PlanRules.SettingKey, JsonSerializer.Serialize(safe, Json), "Cấu hình gói Pro, Max", ct);
        await AuditAsync("PLAN_RULES_UPDATE", "AppSetting", null, new { before, after = safe, request.Reason }, ct);
        return Ok(safe);
    }

    public sealed record PlanHolder(Guid UserId, string? Email, string? DisplayName, PlanTier Tier, PlanSource Source, DateTime StartsAtUtc, DateTime EndsAtUtc, string? Note);
    public sealed record PlanHolderPage(IReadOnlyList<PlanHolder> Items, int Total, int Page, int PageSize, int Pro, int Max, int Trial, int ExpiringIn7Days);

    [HttpGet("holders")]
    [ProducesResponseType(typeof(PlanHolderPage), StatusCodes.Status200OK)]
    public async Task<IActionResult> Holders([FromQuery] PlanTier? tier, [FromQuery] bool expiring = false, [FromQuery] string? search = null, [FromQuery] int page = 1, CancellationToken ct = default)
    {
        const int size = 30;
        page = Math.Max(1, page);
        var now = _clock.UtcNow;
        var soon = now.AddDays(7);
        var live = _db.PlanPeriods.AsNoTracking().Where(p => p.RevokedAtUtc == null && p.StartsAtUtc <= now && p.EndsAtUtc > now);
        var counts = await live.GroupBy(p => new { p.Tier, p.Source }).Select(g => new { g.Key.Tier, g.Key.Source, Count = g.Count() }).ToListAsync(ct);
        // Có khoảng nối tiếp phía sau thì chưa phải sắp hết hạn
        var ending = live.Where(p => p.EndsAtUtc <= soon && !_db.PlanPeriods.Any(n => n.UserId == p.UserId && n.RevokedAtUtc == null && n.EndsAtUtc > soon));
        int endingCount = await ending.CountAsync(ct);

        var rows = from p in expiring ? ending : live
                   join u in _db.Users.AsNoTracking() on p.UserId equals u.Id
                   select new { p, u.Email, u.NormalizedEmail, u.DisplayName };
        if (tier is { } wanted) rows = rows.Where(r => r.p.Tier == wanted);
        if (search?.Trim().ToUpperInvariant() is { Length: > 0 } text) rows = rows.Where(r => r.NormalizedEmail != null && r.NormalizedEmail.Contains(text));
        int total = await rows.CountAsync(ct);
        var items = await rows.OrderBy(r => r.p.EndsAtUtc).Skip((page - 1) * size).Take(size)
            .Select(r => new PlanHolder(r.p.UserId, r.Email, r.DisplayName, r.p.Tier, r.p.Source, r.p.StartsAtUtc, r.p.EndsAtUtc, r.p.Note)).ToListAsync(ct);
        return Ok(new PlanHolderPage(items, total, page, size,
            counts.Where(c => c.Tier == PlanTier.Pro).Sum(c => c.Count), counts.Where(c => c.Tier == PlanTier.Max).Sum(c => c.Count),
            counts.Where(c => c.Source == PlanSource.Trial).Sum(c => c.Count), endingCount));
    }

    public sealed record GrantPlanRequest(PlanTier Tier, int Days, string Reason, Guid IdempotencyKey);
    public sealed record GrantEnergyRequest(int Amount, string Reason, Guid IdempotencyKey);
    public sealed record ReasonRequest(string Reason);

    /// <summary>Tặng hoặc gia hạn: đang có gói thì nối thêm vào cuối.</summary>
    [HttpPost("users/{userId:guid}/grant")]
    [ProducesResponseType(typeof(Entitlements), StatusCodes.Status200OK)]
    public async Task<IActionResult> Grant(Guid userId, [FromBody] GrantPlanRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var result = await _plans.GrantAsync(userId, request.Tier, request.Days, request.IdempotencyKey.ToString("N"), request.Reason.Trim(), ct);
        if (!result.IsSuccess) return Failure(result.ErrorCode, result.ErrorMessage);
        await AuditAsync("PLAN_GRANT", "User", userId, new { tier = request.Tier.ToString(), request.Days, request.Reason }, ct);
        return Ok(result.Value);
    }

    [HttpPost("users/{userId:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid userId, [FromBody] ReasonRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        var result = await _plans.RevokeAllAsync(userId, request.Reason.Trim(), ct);
        if (!result.IsSuccess) return Failure(result.ErrorCode, result.ErrorMessage);
        await AuditAsync("PLAN_REVOKE", "User", userId, new { request.Reason, periods = result.Value }, ct);
        return Ok(new { revoked = result.Value });
    }

    [HttpPost("users/{userId:guid}/energy")]
    [ProducesResponseType(typeof(EnergyDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GrantEnergy(Guid userId, [FromBody] GrantEnergyRequest request, CancellationToken ct)
    {
        if (MissingReason(request.Reason) is { } error) return error;
        if (request.Amount is 0 or < -1000 or > 1000) return Failure("INVALID_AMOUNT", "Số năng lượng phải từ -1000 đến 1000 và khác 0.", StatusCodes.Status400BadRequest);
        if (!await _db.Users.AnyAsync(u => u.Id == userId, ct)) return NotFound();
        var energy = await _energy.GrantAsync(userId, request.Amount, request.IdempotencyKey.ToString("N"), request.Reason.Trim(), ct);
        await AuditAsync("ENERGY_GRANT", "User", userId, new { request.Amount, request.Reason }, ct);
        return Ok(energy);
    }

    public sealed record EnergyDay(DateOnly Day, int Charged, int Practice, int Combo, int Bought, int Refunded, int RanOut);
    public sealed record EnergyInsight(int Learners7Days, int RanOut7Days, int LeftAfterRunningOut, double LeftShare, string Advice, IReadOnlyList<EnergyDay> Days, string AdviceCode);

    /// <summary>
    /// Có ai bỏ đi ngay sau khi hết năng lượng không: người hết năng lượng từ 2 đến 9 ngày trước mà từ đó không học thêm gì.
    /// </summary>
    [HttpGet("energy-insight")]
    [ProducesResponseType(typeof(EnergyInsight), StatusCodes.Status200OK)]
    public async Task<IActionResult> Insight(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var today = DateOnly.FromDateTime(now);
        var from = today.AddDays(-13);
        var rows = await _db.EnergyTransactions.AsNoTracking().Where(t => t.DateLocal >= from)
            .GroupBy(t => new { t.DateLocal, t.Reason }).Select(g => new { g.Key.DateLocal, g.Key.Reason, Sum = g.Sum(t => t.Amount), Count = g.Count() }).ToListAsync(ct);
        int Sum(DateOnly day, EnergyReason reason) => rows.Where(r => r.DateLocal == day && r.Reason == reason).Sum(r => r.Sum);
        var days = Enumerable.Range(0, 14).Select(i => from.AddDays(i)).Select(day => new EnergyDay(day,
            -Sum(day, EnergyReason.LessonStart), Sum(day, EnergyReason.PracticeReward), Sum(day, EnergyReason.ComboBonus), Sum(day, EnergyReason.ShopRefill),
            Sum(day, EnergyReason.LessonRefund), rows.Where(r => r.DateLocal == day && r.Reason == EnergyReason.RanOut).Sum(r => r.Count))).ToList();

        var weekAgo = today.AddDays(-6);
        int learners = await _db.DailyActivities.AsNoTracking().Where(a => a.ActivityDateLocal >= weekAgo).Select(a => a.UserId).Distinct().CountAsync(ct);
        int ranOut = await _db.EnergyTransactions.AsNoTracking().Where(t => t.Reason == EnergyReason.RanOut && t.DateLocal >= weekAgo).Select(t => t.UserId).Distinct().CountAsync(ct);

        DateOnly first = today.AddDays(-9), last = today.AddDays(-2);
        var hits = await _db.EnergyTransactions.AsNoTracking().Where(t => t.Reason == EnergyReason.RanOut && t.DateLocal >= first && t.DateLocal <= last)
            .GroupBy(t => t.UserId).Select(g => new { UserId = g.Key, Day = g.Max(t => t.DateLocal) }).ToListAsync(ct);
        var ids = hits.Select(h => h.UserId).ToList();
        var lastStudy = await _db.DailyActivities.AsNoTracking().Where(a => ids.Contains(a.UserId))
            .GroupBy(a => a.UserId).Select(g => new { UserId = g.Key, Day = g.Max(a => a.ActivityDateLocal) }).ToDictionaryAsync(g => g.UserId, g => g.Day, ct);
        int left = hits.Count(h => !lastStudy.TryGetValue(h.UserId, out var day) || day <= h.Day);
        double share = hits.Count == 0 ? 0 : Math.Round((double)left / hits.Count, 3);
        string advice = hits.Count < 20 ? "Chưa đủ số liệu để kết luận (cần ít nhất 20 người từng hết năng lượng)."
            : share >= 0.4 ? "Nhiều người bỏ đi sau khi hết năng lượng. Nên giảm giá mỗi bài hoặc tăng thưởng ôn tập."
            : "Đa số vẫn quay lại học sau khi hết năng lượng.";
        return Ok(new EnergyInsight(learners, ranOut, left, share, advice, days,
            hits.Count < 20 ? "unknown" : share >= 0.4 ? "strict" : "fine"));
    }

    public sealed record RevenueRow(string Name, int AmountVnd, int Orders);
    public sealed record AiDay(DateOnly Day, int Turns, int Users, decimal CostUsd);

    /// <param name="CostPerUserUsd">Chi phí ước tính trung bình cho mỗi người có dùng AI trong 30 ngày qua.</param>
    public sealed record PlanReport(IReadOnlyList<RevenueRow> RevenueThisMonth, IReadOnlyList<AiDay> AiDays, int AiUsers30Days, decimal AiCost30DaysUsd,
        decimal CostPerUserUsd, int SharedExplanations, int ReusedExplanations, bool AiFailing);

    /// <summary>Tiền vào theo loại hàng, và AI đã dùng bao nhiêu lượt, hết khoảng bao nhiêu tiền.</summary>
    [HttpGet("report")]
    [ProducesResponseType(typeof(PlanReport), StatusCodes.Status200OK)]
    public async Task<IActionResult> Report(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var local = PaymentRules.ToVietnamTime(now);
        var monthStart = PaymentRules.FromVietnamTime(new DateTime(local.Year, local.Month, 1));
        var paid = await _db.PaymentOrders.AsNoTracking().Where(o => o.Status == PaymentOrderStatus.Paid && o.PaidAtUtc >= monthStart)
            .GroupBy(o => new { o.Kind, o.Tier }).Select(g => new { g.Key.Kind, g.Key.Tier, Amount = g.Sum(o => o.AmountVnd), Orders = g.Count() }).ToListAsync(ct);
        var revenue = paid.OrderBy(r => r.Kind).ThenBy(r => r.Tier)
            .Select(r => new RevenueRow(r.Kind == ProductKind.Plan ? $"Gói {r.Tier}" : "Kim cương", r.Amount, r.Orders)).ToList();

        var today = DateOnly.FromDateTime(now);
        var from = today.AddDays(-29);
        var logs = await _db.AiTutorUsageLogs.AsNoTracking().Where(u => u.UsageDateUtc >= from)
            .Select(u => new { u.UserId, u.UsageDateUtc, u.TurnsUsed, u.TotalEstimatedCostUsd }).ToListAsync(ct);
        var days = Enumerable.Range(0, 14).Select(i => today.AddDays(i - 13)).Select(day =>
        {
            var rows = logs.Where(l => l.UsageDateUtc == day).ToList();
            return new AiDay(day, rows.Sum(l => l.TurnsUsed), rows.Count, rows.Sum(l => l.TotalEstimatedCostUsd));
        }).ToList();
        int users = logs.Select(l => l.UserId).Distinct().Count();
        decimal cost = logs.Sum(l => l.TotalEstimatedCostUsd);
        int shared = await _db.AiExplanations.CountAsync(ct), uses = await _db.AiExplanations.SumAsync(e => e.Uses, ct);
        return Ok(new PlanReport(revenue, days, users, cost, users == 0 ? 0 : Math.Round(cost / users, 4), shared, Math.Max(0, uses - shared), AiHealth.IsFailing));
    }

    private async Task SaveSettingAsync(string key, string json, string description, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == key, ct);
        if (setting is null)
        {
            setting = new AppSetting { Key = key, Description = description, CreatedAt = now };
            _db.AppSettings.Add(setting);
        }

        setting.ValueJson = json;
        setting.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);
    }

    private ObjectResult? MissingReason(string? reason) => reason?.Trim().Length >= MinReason
        ? null
        : Failure("REASON_REQUIRED", $"Bắt buộc nhập lý do, tối thiểu {MinReason} ký tự.", StatusCodes.Status400BadRequest);

    private ObjectResult Failure(string? code, string? message, int status = StatusCodes.Status409Conflict) => Problem(title: code, detail: message, statusCode: status);

    private Task AuditAsync(string action, string type, Guid? id, object data, CancellationToken ct) =>
        _audit.RecordAsync(User.GetUserId(), action, type, id?.ToString(), data, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
}
