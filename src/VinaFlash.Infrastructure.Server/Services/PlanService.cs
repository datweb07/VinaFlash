using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Plans;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Payments;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Bán, dùng thử, tặng, thu hồi gói Pro và Max. Trả trước theo thời gian, không bao giờ tự trừ tiền.</summary>
public sealed class PlanService : IPlanService
{
    private const int MaxTries = 4;
    private const int DefaultProMonthlyVnd = 49_000;
    private const int DefaultMaxMonthlyVnd = 99_000;

    private readonly AppDbContext _db;
    private readonly IEntitlementService _entitlements;
    private readonly IStreakService _streaks;
    private readonly IXpStreakCalculator _calculator;
    private readonly IAgeGuard _age;
    private readonly IAiTutor _ai;
    private readonly AiTutorOptions _aiOptions;
    private readonly INotificationService _notifications;
    private readonly IDateTimeProvider _clock;
    private readonly PaymentOptions _payment;
    private readonly IFeatureService _features;

    public PlanService(AppDbContext db, IEntitlementService entitlements, IStreakService streaks, IXpStreakCalculator calculator, IAgeGuard age,
        IAiTutor ai, INotificationService notifications, IDateTimeProvider clock, IOptions<PaymentOptions> payment, IFeatureService features, IOptions<AiTutorOptions> aiOptions)
    {
        _db = db;
        _entitlements = entitlements;
        _streaks = streaks;
        _calculator = calculator;
        _age = age;
        _ai = ai;
        _aiOptions = aiOptions.Value;
        _notifications = notifications;
        _clock = clock;
        _payment = payment.Value;
        _features = features;
    }

    public async Task<bool> IsSellableAsync(PlanTier tier, CancellationToken ct = default)
    {
        if (!_payment.CanSell) return false;
        var rules = await _entitlements.GetRulesAsync(ct);
        return tier switch
        {
            PlanTier.Pro => rules.SellPro,
            PlanTier.Max => rules.SellMax && await IsAiReadyAsync(ct),
            _ => false
        };
    }

    /// <summary>Đang bán, và trang Tính năng không tạm dừng bán với người này. Gói đang dùng không bị ảnh hưởng.</summary>
    private async Task<bool> CanBuyAsync(Guid userId, PlanTier tier, CancellationToken ct) =>
        await IsSellableAsync(tier, ct) && await _features.IsOnAsync(FeatureCodes.Plans, userId, ct) && await IsForAsync(userId, tier, ct);

    /// <summary>Quyền lợi chính của Max là AI, mà AI không mở cho người chưa đủ tuổi: không bán thứ họ không dùng được.</summary>
    public async Task<bool> IsForAsync(Guid userId, PlanTier tier, CancellationToken ct = default)
    {
        if (tier != PlanTier.Max) return true;
        int? birthYear = await _db.UserPrivacyCompliances.AsNoTracking().Where(c => c.UserId == userId).Select(c => c.BirthYear).FirstOrDefaultAsync(ct);
        return AiAge.Of(birthYear, _aiOptions.MinimumAge, _clock.UtcNow) != AiAgeState.TooYoung;
    }

    private async Task<bool> IsAiReadyAsync(CancellationToken ct)
    {
        if (_ai.ProviderName == FakeAiTutorProvider.Name || AiHealth.IsFailing) return false;
        // Gia sư chỉ mở cho vài người thì chưa thể bán Max cho tất cả
        return await _features.IsOnAsync(FeatureCodes.AiTutor, null, ct);
    }

    public async Task<PlanCatalogDto> GetCatalogAsync(Guid userId, bool isAdmin, CancellationToken ct = default)
    {
        var rules = await _entitlements.GetRulesAsync(ct);
        var mine = await _entitlements.GetAsync(userId, ct);
        bool restricted = await _age.IsRestrictedAsync(userId, ct);
        bool pro = await CanBuyAsync(userId, PlanTier.Pro, ct), max = await CanBuyAsync(userId, PlanTier.Max, ct);
        bool trial = pro && await _features.IsOnAsync(FeatureCodes.Trial, userId, ct);
        var products = restricted || !(pro || max) ? [] : await _db.TopUpPackages.AsNoTracking()
            .Where(p => p.Kind == ProductKind.Plan && p.IsActive && (isAdmin || !p.AdminOnly))
            .OrderBy(p => p.SortOrder).ThenBy(p => p.PriceVnd).ToListAsync(ct);
        return new PlanCatalogDto(pro || max, restricted, trial && !restricted && await CanTryAsync(userId, rules, ct), rules.TrialDays, rules.MaxAiTurnsPerDay, mine,
            products.Where(p => p.Tier == PlanTier.Max ? max : pro)
                .Select(p => new PlanProductDto(p.Id, p.Tier, p.Name, p.DurationDays, p.PriceVnd, (int)Math.Round(p.PriceVnd * 30.0 / Math.Max(30, p.DurationDays)))).ToList());
    }

    public async Task<Result<PlanQuoteDto>> QuoteAsync(Guid userId, Guid productId, CancellationToken ct = default)
    {
        var product = await _db.TopUpPackages.AsNoTracking().FirstOrDefaultAsync(p => p.Id == productId && p.Kind == ProductKind.Plan && p.IsActive, ct);
        if (product is null || !await CanBuyAsync(userId, product.Tier, ct)) return Result<PlanQuoteDto>.Failure("PACKAGE_NOT_FOUND", "Gói này hiện không bán.");

        // Tính trên bản không theo dõi nên không có gì bị lưu
        var now = _clock.UtcNow;
        var mine = await _db.PlanPeriods.AsNoTracking().Where(p => p.UserId == userId).ToListAsync(ct);
        double lowerDays = mine.Where(p => PlanMath.IsLive(p, now) && p.Tier < product.Tier)
            .Sum(p => (p.EndsAtUtc - (p.StartsAtUtc > now ? p.StartsAtUtc : now)).TotalDays);
        var (pro, max) = await MonthlyPricesAsync(ct);
        var added = PlanMath.Add(mine, New(userId, product.Tier, PlanSource.Purchase, "quote", now), TimeSpan.FromDays(product.DurationDays), now, pro, max);
        double convertedDays = added.Where(p => p.Source == PlanSource.Conversion).Sum(p => (p.EndsAtUtc - p.StartsAtUtc).TotalDays);
        return Result<PlanQuoteDto>.Success(new PlanQuoteDto(product.Tier, added[0].StartsAtUtc, added[^1].EndsAtUtc, (int)Math.Round(lowerDays), (int)Math.Round(convertedDays)));
    }

    private async Task<bool> CanTryAsync(Guid userId, PlanRules rules, CancellationToken ct) =>
        rules.TrialDays > 0 && !await _db.PlanPeriods.IgnoreQueryFilters().AnyAsync(p => p.UserId == userId, ct);

    public async Task<Result<Entitlements>> StartTrialAsync(Guid userId, CancellationToken ct = default)
    {
        if (!await IsSellableAsync(PlanTier.Pro, ct)) return Result<Entitlements>.Failure("TRIAL_CLOSED", "Hiện chưa mở dùng thử.");
        if (!await _features.IsOnAsync(FeatureCodes.Plans, userId, ct) || !await _features.IsOnAsync(FeatureCodes.Trial, userId, ct))
        {
            return Result<Entitlements>.Failure(FeatureService.ErrorCode, FeatureService.OffMessage(FeatureCodes.Trial));
        }
        if (await _age.IsRestrictedAsync(userId, ct)) return Result<Entitlements>.Failure(AgeGuard.ErrorCode, "Bạn chưa đủ 16 tuổi nên chưa dùng thử được.");
        var rules = await _entitlements.GetRulesAsync(ct);
        return await ChangeAsync(userId, async now =>
        {
            if (!await CanTryAsync(userId, rules, ct)) return Result<Entitlements>.Failure("TRIAL_USED", "Mỗi tài khoản được dùng thử một lần, khi chưa từng có gói.");
            await AddAsync(New(userId, PlanTier.Pro, PlanSource.Trial, $"trial:{userId:N}", now), TimeSpan.FromDays(rules.TrialDays), now, ct);
            await _db.SaveChangesAsync(ct);
            return Result<Entitlements>.Success(await _entitlements.GetAsync(userId, ct));
        }, ct);
    }

    public async Task<StreakRepairDto> GetRepairAsync(Guid userId, CancellationToken ct = default)
    {
        var rights = await _entitlements.GetAsync(userId, ct);
        var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (stats is null) return new StreakRepairDto(0, rights.StreakRepairsLeft);
        int effective = await _streaks.GetEffectiveAsync(stats, ct);
        var plan = StreakRepair.For(stats, _calculator.ResolveLocalDate(_clock.UtcNow, stats.TimeZoneId), effective);
        return new StreakRepairDto(effective, rights.StreakRepairsLeft, plan?.Streak ?? 0);
    }

    public Task<Result<StreakRepairDto>> RepairStreakAsync(Guid userId, CancellationToken ct = default) =>
        ChangeAsync(userId, async now =>
        {
            var rights = await _entitlements.GetAsync(userId, ct);
            if (rights.StreakRepairsPerMonth == 0) return Fail("PLAN_REQUIRED", "Sửa chuỗi ngày là quyền lợi của Pro và Max.");
            if (rights.StreakRepairsLeft == 0) return Fail("REPAIR_LIMIT", "Bạn đã dùng hết lượt sửa chuỗi của tháng này.");

            var stats = await _db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == userId, ct);
            var today = _calculator.ResolveLocalDate(now, stats?.TimeZoneId);
            var plan = stats is null ? null : StreakRepair.For(stats, today, await _streaks.GetEffectiveAsync(stats, ct));
            if (stats is null || plan is null) return Fail("NOTHING_TO_REPAIR", "Hiện không có chuỗi nào cần sửa. Chỉ sửa được khi nghỉ không quá 3 ngày.");

            var covered = await _db.StreakFreezeUsages.Where(u => u.UserId == userId && plan.Missed.Contains(u.DateLocal)).Select(u => u.DateLocal).ToListAsync(ct);
            _db.StreakFreezeUsages.AddRange(plan.Missed.Except(covered)
                .Select(day => new StreakFreezeUsage { UserId = userId, DateLocal = day, CreatedAt = now, UpdatedAt = now }));
            stats.CurrentStreak = plan.Streak;
            stats.LongestStreak = Math.Max(stats.LongestStreak, plan.Streak);
            stats.LastStudyDateLocal = plan.LastDay;
            (stats.LostStreak, stats.LostStreakLastDay, stats.LostStreakOn) = (0, null, null);
            stats.MarkUpdated(now);

            int number = rights.StreakRepairsPerMonth - rights.StreakRepairsLeft + 1;
            _db.PlanUsages.Add(new PlanUsage
            {
                UserId = userId, Kind = EntitlementService.RepairKind, UniqueKey = $"{EntitlementService.MonthKey(userId, now)}{number}",
                Detail = $"Nối lại chuỗi {plan.Streak} ngày", CreatedAt = now, UpdatedAt = now
            });
            await _db.SaveChangesAsync(ct);
            return Result<StreakRepairDto>.Success(new StreakRepairDto(plan.Streak, rights.StreakRepairsLeft - 1));

            static Result<StreakRepairDto> Fail(string code, string message) => Result<StreakRepairDto>.Failure(code, message);
        }, ct);

    public async Task ApplyOrderAsync(PaymentOrder order, DateTime now, CancellationToken ct = default)
    {
        // Hai đơn của cùng một người được trả cùng lúc phải xếp hàng, nếu không hai khoảng sẽ chồng lên nhau
        await LockUserAsync(order.UserId, ct);
        string key = $"order:{order.Id:N}";
        if (await _db.PlanPeriods.IgnoreQueryFilters().AnyAsync(p => p.IdempotencyKey == key, ct)) return;
        var period = New(order.UserId, order.Tier, PlanSource.Purchase, key, now);
        period.OrderId = order.Id;
        await AddAsync(period, TimeSpan.FromDays(order.DurationDays), now, ct);
    }

    public async Task<double> RevokeOrderAsync(PaymentOrder order, DateTime now, CancellationToken ct = default)
    {
        await LockUserAsync(order.UserId, ct);
        var all = await _db.PlanPeriods.Where(p => p.UserId == order.UserId).ToListAsync(ct);
        var target = all.FirstOrDefault(p => p.OrderId == order.Id);
        return target is null ? 0 : PlanMath.Revoke(all, target, now, "Hoàn tiền");
    }

    public Task<Result<Entitlements>> GrantAsync(Guid userId, PlanTier tier, int days, string idempotencyKey, string note, CancellationToken ct = default) =>
        ChangeAsync(userId, async now =>
        {
            if (tier == PlanTier.Free || days is < 1 or > 3650) return Result<Entitlements>.Failure("INVALID_GRANT", "Chọn Pro hoặc Max và số ngày từ 1 đến 3650.");
            if (!await _db.Users.AnyAsync(u => u.Id == userId, ct)) return Result<Entitlements>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
            string key = $"grant:{idempotencyKey}";
            if (!await _db.PlanPeriods.IgnoreQueryFilters().AnyAsync(p => p.IdempotencyKey == key, ct))
            {
                var period = New(userId, tier, PlanSource.AdminGrant, key, now);
                period.Note = Cut(note);
                await AddAsync(period, TimeSpan.FromDays(days), now, ct);
                await _db.SaveChangesAsync(ct);
            }

            return Result<Entitlements>.Success(await _entitlements.GetAsync(userId, ct));
        }, ct);

    public Task<Result<int>> RevokeAllAsync(Guid userId, string note, CancellationToken ct = default) =>
        ChangeAsync(userId, async now =>
        {
            var live = (await _db.PlanPeriods.Where(p => p.UserId == userId && p.RevokedAtUtc == null && p.EndsAtUtc > now).ToListAsync(ct));
            foreach (var period in live)
            {
                period.RevokedAtUtc = now;
                period.Note = Cut(note);
                period.MarkUpdated(now);
            }

            await _db.SaveChangesAsync(ct);
            return Result<int>.Success(live.Count);
        }, ct);

    /// <summary>Báo trước 7 ngày và 1 ngày. Không có tự động gia hạn nên lời nhắn chỉ báo ngày, không hối thúc.</summary>
    public async Task<int> SendExpiryRemindersAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var soon = now.AddDays(7);
        var users = await _db.PlanPeriods.AsNoTracking()
            .Where(p => p.RevokedAtUtc == null && p.StartsAtUtc <= now && p.EndsAtUtc > now && p.EndsAtUtc <= soon)
            .Select(p => p.UserId).Distinct().ToListAsync(ct);
        int sent = 0;
        foreach (var userId in users)
        {
            var periods = await _db.PlanPeriods.AsNoTracking().Where(p => p.UserId == userId && p.RevokedAtUtc == null && p.EndsAtUtc > now).ToListAsync(ct);
            if (PlanMath.Current(periods, now) is not { } current || PlanMath.EndOfRun(periods, now) is not { } end || end > soon) continue;
            // Còn gói khác nối sau thì chưa hết quyền lợi
            if (periods.Any(p => p.EndsAtUtc > soon)) continue;
            int mark = end - now <= TimeSpan.FromDays(1) ? 1 : 7;
            if (mark == 7 && current.Source == PlanSource.Trial) continue;

            string name = current.Tier == PlanTier.Max ? "Max" : "Pro";
            string day = Application.Payments.PaymentRules.ToVietnamTime(end).ToString("dd/MM/yyyy");
            var result = await _notifications.DispatchAsync(new NotificationDispatchRequest(userId, NotificationCategory.Announcement,
                Title: $"Gói {name} dùng tới {day}",
                Body: "Hết hạn thì bạn về gói miễn phí, tiến độ và phần đã tải vẫn giữ nguyên. Không có khoản nào tự động trừ.",
                DedupeKey: $"plan-end:{end:yyyyMMddHH}:{mark}"), ct);
            if (result.SuppressedReason != "DUPLICATE") sent++;
        }

        return sent;
    }

    // --- Dùng chung ---

    private async Task AddAsync(PlanPeriod period, TimeSpan length, DateTime now, CancellationToken ct)
    {
        var mine = await _db.PlanPeriods.Where(p => p.UserId == period.UserId).ToListAsync(ct);
        var (pro, max) = await MonthlyPricesAsync(ct);
        _db.PlanPeriods.AddRange(PlanMath.Add(mine, period, length, now, pro, max));
    }

    /// <summary>Giá gói 30 ngày đang bán, dùng để đổi phần Pro còn lại sang Max.</summary>
    private async Task<(int Pro, int Max)> MonthlyPricesAsync(CancellationToken ct)
    {
        var prices = await _db.TopUpPackages.AsNoTracking().Where(p => p.Kind == ProductKind.Plan && p.IsActive && !p.AdminOnly && p.DurationDays >= 28 && p.DurationDays <= 31)
            .Select(p => new { p.Tier, p.PriceVnd }).ToListAsync(ct);
        return (prices.FirstOrDefault(p => p.Tier == PlanTier.Pro)?.PriceVnd ?? DefaultProMonthlyVnd, prices.FirstOrDefault(p => p.Tier == PlanTier.Max)?.PriceVnd ?? DefaultMaxMonthlyVnd);
    }

    private async Task<Result<T>> ChangeAsync<T>(Guid userId, Func<DateTime, Task<Result<T>>> action, CancellationToken ct)
    {
        for (int attempt = 1; ; attempt++)
        {
            try
            {
                return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                {
                    _db.ChangeTracker.Clear();
                    await using var tx = await _db.Database.BeginTransactionAsync(ct);
                    await LockUserAsync(userId, ct);
                    var result = await action(_clock.UtcNow);
                    if (result.IsSuccess) await tx.CommitAsync(ct);
                    return result;
                });
            }
            catch (DbUpdateException) when (attempt < MaxTries)
            {
                await Task.Delay(Random.Shared.Next(20, 120), ct);
            }
        }
    }

    /// <summary>SQLite (chỉ dùng khi test) đã khóa cả file lúc mở giao dịch.</summary>
    private Task LockUserAsync(Guid userId, CancellationToken ct) => _db.Database.IsNpgsql()
        ? _db.Database.ExecuteSqlAsync($"SELECT 1 FROM \"AspNetUsers\" WHERE \"Id\" = {userId} FOR UPDATE", ct)
        : Task.CompletedTask;

    private static PlanPeriod New(Guid userId, PlanTier tier, PlanSource source, string key, DateTime now) =>
        new() { UserId = userId, Tier = tier, Source = source, IdempotencyKey = key, CreatedAt = now, UpdatedAt = now };

    private static string Cut(string text) => text.Length <= 300 ? text : text[..300];
}
