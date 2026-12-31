using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed record StudyStreakResult(int StreakBefore, int StreakAfter, bool FreezeUsed);

public interface IStreakService
{
    /// <summary>
    /// Đường DUY NHẤT để ghi chuỗi khi người dùng vừa học (bài học, luyện tập): có tính khiên và tạo tin bảng tin ở mốc đẹp.
    /// Chỉ sửa entity, nơi gọi chịu trách nhiệm SaveChanges.
    /// </summary>
    Task<StudyStreakResult> RecordStudyAsync(UserProfileStats stats, DateOnly todayLocal, DateTime now, CancellationToken ct = default);

    /// <summary>Thưởng xu, kim cương khi chuỗi vừa chạm mốc. Gọi sau khi đã lưu kết quả học. Chống trùng theo ngày.</summary>
    Task<(int Coins, int Gems)> AwardMilestoneAsync(Guid userId, StudyStreakResult streak, DateOnly todayLocal, CancellationToken ct = default);

    Task<int> GetEffectiveAsync(UserProfileStats? stats, CancellationToken ct = default);

    /// <summary>Chuỗi còn hiệu lực của nhiều người cùng lúc, tối đa một truy vấn phụ.</summary>
    Task<IReadOnlyDictionary<Guid, int>> GetEffectiveManyAsync(IReadOnlyCollection<UserProfileStats> stats, CancellationToken ct = default);
}

public sealed class StreakService : IStreakService
{
    private readonly AppDbContext _db;
    private readonly IXpStreakCalculator _calculator;
    private readonly IEconomyService _economy;
    private readonly IDateTimeProvider _clock;

    public StreakService(AppDbContext db, IXpStreakCalculator calculator, IEconomyService economy, IDateTimeProvider clock)
    {
        _db = db;
        _calculator = calculator;
        _economy = economy;
        _clock = clock;
    }

    public async Task<StudyStreakResult> RecordStudyAsync(
        UserProfileStats stats,
        DateOnly todayLocal,
        DateTime now,
        CancellationToken ct = default)
    {
        int before = stats.CurrentStreak;
        int freezes = await _economy.GetStreakFreezeCountAsync(stats.UserId, ct);
        var update = _calculator.UpdateStreakWithFreeze(
            stats.LastStudyDateLocal, todayLocal, stats.CurrentStreak, stats.LongestStreak, freezes);

        bool freezeUsed = false;
        if (update.StreakFreezeConsumed)
        {
            freezeUsed = await _economy.TryConsumeStreakFreezeAsync(stats.UserId, ct);
            if (!freezeUsed)
            {
                // Khiên vừa bị luồng khác dùng mất: tính lại như không có khiên
                update = _calculator.UpdateStreakWithFreeze(
                    stats.LastStudyDateLocal, todayLocal, stats.CurrentStreak, stats.LongestStreak, availableStreakFreezes: 0);
            }
        }

        // Khiên che đúng ngày liền trước ngày học này
        var covered = todayLocal.AddDays(-1);
        if (freezeUsed && !await _db.StreakFreezeUsages.AnyAsync(u => u.UserId == stats.UserId && u.DateLocal == covered, ct))
        {
            _db.StreakFreezeUsages.Add(new StreakFreezeUsage { UserId = stats.UserId, DateLocal = covered, CreatedAt = now, UpdatedAt = now });
        }

        if (before > 1 && update.CurrentStreak == 1 && stats.LastStudyDateLocal is { } lastDay && lastDay < todayLocal.AddDays(-1))
        {
            (stats.LostStreak, stats.LostStreakLastDay, stats.LostStreakOn) = (before, lastDay, todayLocal);
        }

        stats.CurrentStreak = update.CurrentStreak;
        stats.LongestStreak = update.LongestStreak;
        stats.LastStudyDateLocal = update.LastStudyDateLocal;
        stats.MarkUpdated(now);

        await AddMilestoneFeedEventAsync(stats, before, now, ct);
        return new StudyStreakResult(before, stats.CurrentStreak, freezeUsed);
    }

    public async Task<(int Coins, int Gems)> AwardMilestoneAsync(
        Guid userId,
        StudyStreakResult streak,
        DateOnly todayLocal,
        CancellationToken ct = default)
    {
        if (streak.StreakAfter <= streak.StreakBefore || !EconomyRewardCalculator.IsGemStreakMilestone(streak.StreakAfter))
        {
            return (0, 0);
        }

        var formulas = await _economy.GetFormulaSettingsAsync(ct);
        int coins = await CreditAsync(CurrencyType.Coin, formulas.StreakMilestoneCoins, "streak_coins");
        int gems = await CreditAsync(CurrencyType.Gem, formulas.StreakMilestoneGems, "streak_gems");
        return (coins, gems);

        async Task<int> CreditAsync(CurrencyType currency, int amount, string keyPrefix)
        {
            if (amount <= 0) return 0;
            var result = await _economy.CreditAsync(
                userId,
                currency,
                amount,
                WalletTransactionReason.StreakMilestone,
                idempotencyKey: $"{keyPrefix}:{userId:N}:{streak.StreakAfter}:{todayLocal:yyyyMMdd}",
                referenceId: streak.StreakAfter.ToString(),
                note: $"Mốc chuỗi {streak.StreakAfter} ngày liên tiếp",
                enforceDailyCoinCap: false,
                ct: ct);
            return result is { IsSuccess: true, Value: not null } ? result.Value.Amount : 0;
        }
    }

    public async Task<int> GetEffectiveAsync(UserProfileStats? stats, CancellationToken ct = default)
    {
        if (stats is null) return 0;
        var map = await GetEffectiveManyAsync([stats], ct);
        return map[stats.UserId];
    }

    public async Task<IReadOnlyDictionary<Guid, int>> GetEffectiveManyAsync(
        IReadOnlyCollection<UserProfileStats> stats,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var today = stats.ToDictionary(s => s.UserId, s => _calculator.ResolveLocalDate(now, s.TimeZoneId));

        // Chỉ người bỏ lỡ đúng một ngày mới cần biết còn khiên hay không
        var needFreeze = stats
            .Where(s => s.CurrentStreak > 0 && s.LastStudyDateLocal == today[s.UserId].AddDays(-2))
            .Select(s => s.UserId)
            .ToList();

        var freezes = needFreeze.Count == 0
            ? new Dictionary<Guid, int>()
            : await _db.UserInventoryItems.AsNoTracking()
                .Where(i => needFreeze.Contains(i.UserId) && i.Quantity > 0 && (i.ExpiresAtUtc == null || i.ExpiresAtUtc > now) &&
                            i.ShopItem != null && i.ShopItem.Category == ShopItemCategory.StreakFreeze)
                .GroupBy(i => i.UserId)
                .Select(g => new { UserId = g.Key, Count = g.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        return stats.ToDictionary(
            s => s.UserId,
            s => _calculator.GetEffectiveStreak(
                s.LastStudyDateLocal, today[s.UserId], s.CurrentStreak, freezes.GetValueOrDefault(s.UserId)));
    }

    private async Task AddMilestoneFeedEventAsync(UserProfileStats stats, int before, DateTime now, CancellationToken ct)
    {
        if (stats.CurrentStreak <= before || stats.CurrentStreak is not (3 or 7 or 14 or 30 or 50 or 100 or 365)) return;

        string dedupeKey = $"streak:{stats.UserId:N}:{stats.CurrentStreak}";
        if (await _db.ActivityEvents.IgnoreQueryFilters().AsNoTracking().AnyAsync(e => e.DedupeKey == dedupeKey, ct)) return;

        var visibility = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => c.UserId == stats.UserId)
            .Select(c => (ProfileVisibility?)c.Visibility)
            .FirstOrDefaultAsync(ct) ?? ProfileVisibility.Private;

        _db.ActivityEvents.Add(new ActivityEvent
        {
            UserId = stats.UserId,
            EventType = ActivityEventType.StreakMilestone,
            PayloadJson = $"{{\"streakDays\":{stats.CurrentStreak}}}",
            Visibility = visibility,
            DedupeKey = dedupeKey,
            CreatedAt = now,
            UpdatedAt = now
        });
    }
}
