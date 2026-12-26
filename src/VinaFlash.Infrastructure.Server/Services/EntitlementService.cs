using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Nơi duy nhất trả lời "người này được làm gì". Luôn tính từ các khoảng gói đang còn, không lưu sẵn cờ nào.</summary>
public sealed class EntitlementService : IEntitlementService
{
    public const string RepairKind = "streak-repair";

    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;

    public EntitlementService(AppDbContext db, IDateTimeProvider clock)
    {
        _db = db;
        _clock = clock;
    }

    public async Task<PlanRules> GetRulesAsync(CancellationToken ct = default) =>
        PlanRules.Parse(await _db.AppSettings.AsNoTracking().Where(s => s.Key == PlanRules.SettingKey).Select(s => s.ValueJson).FirstOrDefaultAsync(ct));

    public async Task<Entitlements> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var rules = await GetRulesAsync(ct);
        var periods = await _db.PlanPeriods.AsNoTracking().Where(p => p.UserId == userId && p.RevokedAtUtc == null && p.EndsAtUtc > now).ToListAsync(ct);
        if (PlanMath.Current(periods, now) is not { } current) return Entitlements.For(PlanTier.Free, rules, now);

        string month = MonthKey(userId, now);
        int repairs = await _db.PlanUsages.CountAsync(u => u.UserId == userId && u.Kind == RepairKind && u.UniqueKey.StartsWith(month), ct);
        return Entitlements.For(current.Tier, rules, now, PlanMath.EndOfRun(periods, now), current.Source == PlanSource.Trial, repairs);
    }

    public static string MonthKey(Guid userId, DateTime utcNow) => $"repair:{userId:N}:{utcNow:yyyyMM}:";
}
