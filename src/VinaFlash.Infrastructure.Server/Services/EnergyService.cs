using System.Collections.Concurrent;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Nơi duy nhất được đổi số dư năng lượng. Mỗi lần đổi kèm một dòng sổ có khóa chống lặp, nên gửi lại bao nhiêu lần cũng tính một lần.
/// </summary>
public sealed class EnergyService : IEnergyService
{
    private const int MaxTries = 5;
    private const int MaxRefundsPerDay = 3;
    private const int OfflineDaysAccepted = 30;

    // Xếp hàng theo người trong một máy chủ; giữa nhiều máy chủ thì RowVersion và khóa duy nhất lo phần còn lại
    private static readonly ConcurrentDictionary<Guid, SemaphoreSlim> UserLocks = new();

    private readonly AppDbContext _db;
    private readonly IEconomyService _economy;
    private readonly IEntitlementService _entitlements;
    private readonly IXpStreakCalculator _calculator;
    private readonly IDateTimeProvider _clock;
    private readonly IFeatureService _features;

    public EnergyService(AppDbContext db, IEconomyService economy, IEntitlementService entitlements, IXpStreakCalculator calculator, IDateTimeProvider clock,
        IFeatureService features)
    {
        _db = db;
        _economy = economy;
        _entitlements = entitlements;
        _calculator = calculator;
        _clock = clock;
        _features = features;
    }

    /// <summary>Mọi thứ cần biết về một người trong một lần xử lý.</summary>
    private sealed record Scene(Guid UserId, EnergyRules Rules, EnergyAccount Account, DateTime Now, DateOnly Today, string TimeZoneId,
        UnlimitedReason Unlimited, DateTime? UnlimitedUntilUtc)
    {
        public bool IsUnlimited => Unlimited != UnlimitedReason.None;
    }

    public async Task<EnergyRules> GetRulesAsync(CancellationToken ct = default) =>
        EnergyRules.Parse(await _db.AppSettings.AsNoTracking().Where(s => s.Key == EnergyRules.SettingKey).Select(s => s.ValueJson).FirstOrDefaultAsync(ct))
            with
        { Enabled = await _features.IsOnAsync(FeatureCodes.Energy, null, ct) };

    public async Task<EnergyDto> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled) return Off(rules);

        // Đa số lần gọi không có gì để ghi nên không mở giao dịch
        var account = await _db.EnergyAccounts.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account is not null)
        {
            var scene = await SceneAsync(userId, rules, account, ct);
            if (scene.Today <= account.RefilledOn) return await ToDtoAsync(scene, ct);
        }

        return await ChangeAsync(userId, rules, scene => ToDtoAsync(scene, ct), ct);
    }

    public async Task<Result<StartLessonResult>> StartLessonAsync(Guid userId, StartLessonRequest request, CancellationToken ct = default)
    {
        if (!await _db.Lessons.AsNoTracking().AnyAsync(l => l.Id == request.LessonId, ct))
        {
            return Result<StartLessonResult>.Failure("LESSON_NOT_FOUND", "Không tìm thấy bài học này.");
        }

        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled) return Result<StartLessonResult>.Success(new StartLessonResult(true, 0, Off(rules)));

        return await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"start:{request.Key:N}";
            var earlier = await FindAsync(key, ct);
            if (earlier is not null)
            {
                return earlier.UserId == userId
                    ? Started(true, -earlier.Amount, await ToDtoAsync(scene, ct))
                    : Result<StartLessonResult>.Failure("IDEMPOTENCY_CONFLICT", "Lượt học này thuộc tài khoản khác.");
            }

            if (await IsFreeLessonAsync(userId, request.LessonId, scene.Now, ct)) return Started(true, 0, await ToDtoAsync(scene, ct));

            bool first = !await _db.LessonAttempts.AsNoTracking().AnyAsync(a => a.UserId == userId, ct);
            int cost = EnergyMath.CostOf(rules, scene.IsUnlimited, completed: false, alreadyPaid: false, first);
            if (cost > scene.Account.Balance)
            {
                string missKey = $"ranout:{request.Key:N}";
                if (await FindAsync(missKey, ct) is null) Write(scene, 0, EnergyReason.RanOut, missKey, request.LessonId);
                await _db.SaveChangesAsync(ct);
                return Started(false, 0, await ToDtoAsync(scene, ct));
            }

            Write(scene, -cost, EnergyReason.LessonStart, key, request.LessonId);
            await _db.SaveChangesAsync(ct);
            return Started(true, cost, await ToDtoAsync(scene, ct));
        }, ct);

        static Result<StartLessonResult> Started(bool allowed, int charged, EnergyDto energy) =>
            Result<StartLessonResult>.Success(new StartLessonResult(allowed, charged, energy));
    }

    public async Task<EnergyDto> RefundLessonAsync(Guid userId, Guid lessonId, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled) return Off(rules);
        return await ChangeAsync(userId, rules, async scene =>
        {
            var start = await _db.EnergyTransactions.AsNoTracking()
                .Where(t => t.UserId == userId && t.LessonId == lessonId && t.Reason == EnergyReason.LessonStart)
                .OrderByDescending(t => t.CreatedAt).FirstOrDefaultAsync(ct);
            // Chỉ hoàn đúng số đã trừ, trong ngày, khi chưa nộp lượt học nào của bài đó
            if (start is not null && start.Amount < 0 && start.DateLocal == scene.Today)
            {
                string key = $"refund:{start.Id:N}";
                bool finished = await _db.LessonAttempts.AsNoTracking().AnyAsync(a => a.UserId == userId && a.LessonId == lessonId && a.CreatedAt >= start.CreatedAt, ct);
                int refunds = await _db.EnergyTransactions.CountAsync(t => t.UserId == userId && t.Reason == EnergyReason.LessonRefund && t.DateLocal == scene.Today, ct);
                if (!finished && refunds < MaxRefundsPerDay && await FindAsync(key, ct) is null)
                {
                    Write(scene, -start.Amount, EnergyReason.LessonRefund, key, lessonId);
                    await _db.SaveChangesAsync(ct);
                }
            }

            return await ToDtoAsync(scene, ct);
        }, ct);
    }

    public async Task<Result<EnergyDto>> BuyAsync(Guid userId, BuyEnergyRequest request, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        int price = request.Currency == CurrencyType.Gem ? rules.RefillGems : rules.RefillCoins;
        if (!rules.Enabled || rules.RefillsPerDay == 0 || price <= 0) return Fail("ENERGY_NOT_FOR_SALE", "Hiện chưa đổi được năng lượng.");

        return await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"shop:{userId:N}:{request.IdempotencyKey:N}";
            if (await FindAsync(key, ct) is not null) return Result<EnergyDto>.Success(await ToDtoAsync(scene, ct));
            if (scene.IsUnlimited) return Fail("ENERGY_UNLIMITED", "Bạn đang học không giới hạn nên không cần đổi thêm.");
            if (await CountTodayAsync(scene, EnergyReason.ShopRefill, ct) >= rules.RefillsPerDay)
            {
                return Fail("ENERGY_REFILL_LIMIT", $"Hôm nay bạn đã đổi đủ {rules.RefillsPerDay} lần. Ôn tập vẫn được cộng năng lượng nhé.");
            }

            var paid = await _economy.DebitAsync(userId, request.Currency, price, WalletTransactionReason.EnergyRefill, $"energy_{key}", note: "Đổi năng lượng", ct: ct);
            if (!paid.IsSuccess) return Fail(paid.ErrorCode!, paid.ErrorMessage!);
            Write(scene, rules.Max, EnergyReason.ShopRefill, key);
            await _db.SaveChangesAsync(ct);
            return Result<EnergyDto>.Success(await ToDtoAsync(scene, ct));
        }, ct);

        static Result<EnergyDto> Fail(string code, string message) => Result<EnergyDto>.Failure(code, message);
    }

    /// <summary>
    /// Ghi lại những gì đã xảy ra lúc mất mạng. Không bao giờ từ chối: người học đã học xong rồi.
    /// Lượt của ngày hôm trước chỉ ghi nhận với số 0, vì bình hôm nay đã đầy lại.
    /// </summary>
    public async Task<EnergyDto> SyncAsync(Guid userId, IReadOnlyList<OfflineEnergyEntry> entries, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled) return Off(rules);
        foreach (var entry in entries.Take(SyncEnergyRequest.MaxEntries).OrderBy(e => e.AtUtc))
        {
            switch (entry.Kind)
            {
                case OfflineEnergyKind.Lesson when entry.LessonId is { } lessonId:
                    await SyncLessonAsync(userId, rules, entry, lessonId, ct);
                    break;
                case OfflineEnergyKind.Practice when await _db.PracticeSessionLogs.AsNoTracking().AnyAsync(p => p.Id == entry.Key && p.UserId == userId, ct):
                    await RewardPracticeAsync(userId, entry.Key, ct);
                    break;
                case OfflineEnergyKind.RanOut:
                    await ChangeAsync(userId, rules, async scene =>
                    {
                        string key = $"ranout:{entry.Key:N}";
                        if (await FindAsync(key, ct) is not null) return false;
                        Write(scene, 0, EnergyReason.RanOut, key, await KnownLessonAsync(entry.LessonId, ct), LocalDate(scene, entry.AtUtc));
                        await _db.SaveChangesAsync(ct);
                        return true;
                    }, ct);
                    break;
            }
        }

        return await GetAsync(userId, ct);
    }

    private async Task SyncLessonAsync(Guid userId, EnergyRules rules, OfflineEnergyEntry entry, Guid lessonId, CancellationToken ct)
    {
        if (await KnownLessonAsync(lessonId, ct) is null) return;
        await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"start:{entry.Key:N}";
            var at = Clamp(entry.AtUtc, scene.Now);
            if (await FindAsync(key, ct) is not null || await IsFreeLessonAsync(userId, lessonId, at, ct)) return false;

            var day = LocalDate(scene, at);
            bool first = !await _db.LessonAttempts.AsNoTracking().AnyAsync(a => a.UserId == userId && a.CompletedAt < at, ct);
            bool unlimited = scene.IsUnlimited || scene.Account.WelcomeUntilUtc > at;
            int cost = day < scene.Today ? 0 : EnergyMath.CostOf(rules, unlimited, completed: false, alreadyPaid: false, first);
            Write(scene, -Math.Min(cost, scene.Account.Balance), EnergyReason.LessonStart, key, lessonId, day, "Học lúc mất mạng");
            await _db.SaveChangesAsync(ct);
            return true;
        }, ct);
    }

    public async Task<int> RewardPracticeAsync(Guid userId, Guid sessionId, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled || rules.PracticeReward == 0) return 0;
        return await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"practice:{sessionId:N}";
            if (scene.IsUnlimited || await FindAsync(key, ct) is not null) return 0;
            if (await CountTodayAsync(scene, EnergyReason.PracticeReward, ct) >= rules.PracticeRewardsPerDay) return 0;
            Write(scene, rules.PracticeReward, EnergyReason.PracticeReward, key);
            await _db.SaveChangesAsync(ct);
            return rules.PracticeReward;
        }, ct);
    }

    public async Task<int> RewardComboAsync(Guid userId, Guid attemptId, Guid lessonId, int claimed, int correctCount, CancellationToken ct = default)
    {
        if (claimed <= 0) return 0;
        var rules = await GetRulesAsync(ct);
        if (!rules.Enabled) return 0;
        return await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"combo:{attemptId:N}";
            if (scene.IsUnlimited || await FindAsync(key, ct) is not null) return 0;
            int won = await _db.EnergyTransactions.Where(t => t.UserId == userId && t.Reason == EnergyReason.ComboBonus && t.DateLocal == scene.Today)
                .SumAsync(t => (int?)t.Amount, ct) ?? 0;
            int amount = EnergyMath.AcceptCombo(rules, claimed, correctCount, won);
            if (amount == 0) return 0;
            Write(scene, amount, EnergyReason.ComboBonus, key, lessonId);
            await _db.SaveChangesAsync(ct);
            return amount;
        }, ct);
    }

    public async Task<EnergyDto> GrantAsync(Guid userId, int amount, string idempotencyKey, string note, CancellationToken ct = default)
    {
        var rules = await GetRulesAsync(ct);
        return await ChangeAsync(userId, rules, async scene =>
        {
            string key = $"admin:{idempotencyKey}";
            if (await FindAsync(key, ct) is null)
            {
                // Quản trị viên có thể trừ, nhưng bình không bao giờ âm
                Write(scene, Math.Max(amount, -scene.Account.Balance), EnergyReason.AdminGrant, key, note: note);
                await _db.SaveChangesAsync(ct);
            }

            return await ToDtoAsync(scene, ct);
        }, ct);
    }

    // --- Dùng chung ---

    /// <summary>
    /// Khóa người dùng, mở giao dịch, tạo bình nếu chưa có và đầy lại nếu sang ngày. Hai yêu cầu đụng nhau thì bên sau chạy lại từ đầu.
    /// Kết quả là Result thất bại thì mọi thay đổi trong giao dịch bị bỏ.
    /// </summary>
    private async Task<T> ChangeAsync<T>(Guid userId, EnergyRules rules, Func<Scene, Task<T>> action, CancellationToken ct)
    {
        var gate = UserLocks.GetOrAdd(userId, _ => new SemaphoreSlim(1, 1));
        await gate.WaitAsync(ct);
        try
        {
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    return await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
                    {
                        _db.ChangeTracker.Clear();
                        await using var tx = await _db.Database.BeginTransactionAsync(ct);
                        var scene = await OpenAsync(userId, rules, ct);
                        var result = await action(scene);
                        if (result is IOutcome { IsSuccess: false })
                        {
                            await tx.RollbackAsync(ct);
                            _db.ChangeTracker.Clear();
                        }
                        else
                        {
                            await tx.CommitAsync(ct);
                        }

                        return result;
                    });
                }
                catch (DbUpdateException) when (attempt < MaxTries)
                {
                    await Task.Delay(Random.Shared.Next(10, 80), ct);
                }
            }
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<Scene> OpenAsync(Guid userId, EnergyRules rules, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var account = await _db.EnergyAccounts.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (account is null)
        {
            var (_, today) = await LocalNowAsync(userId, now, ct);
            var joined = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.CreatedAt).FirstOrDefaultAsync(ct);
            account = new EnergyAccount
            {
                UserId = userId,
                Balance = rules.Max,
                RefilledOn = today,
                // Người có tài khoản từ trước khi có năng lượng được một tuần để làm quen
                WelcomeUntilUtc = joined < now.AddDays(-1) ? now.AddDays(rules.VeteranDays) : joined.AddDays(rules.NewcomerDays),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.EnergyAccounts.Add(account);
            await _db.SaveChangesAsync(ct);
        }

        var scene = await SceneAsync(userId, rules, account, ct);
        var (balance, refilledOn, added) = EnergyMath.Refill(account.Balance, account.RefilledOn, scene.Today, rules);
        if (refilledOn != account.RefilledOn)
        {
            account.RefilledOn = refilledOn;
            if (added > 0) Write(scene, added, EnergyReason.DailyRefill, $"refill:{userId:N}:{refilledOn:yyyyMMdd}");
            else Touch(account, scene.Now);
            await _db.SaveChangesAsync(ct);
        }

        return scene;
    }

    private async Task<Scene> SceneAsync(Guid userId, EnergyRules rules, EnergyAccount account, CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var (zone, today) = await LocalNowAsync(userId, now, ct);
        var rights = await _entitlements.GetAsync(userId, ct);
        var (reason, until) = (UnlimitedReason.None, (DateTime?)null);
        if (rights.UnlimitedEnergy)
        {
            (reason, until) = (UnlimitedReason.Plan, rights.EndsAtUtc);
        }
        else if (account.WelcomeUntilUtc > now)
        {
            var joined = await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.CreatedAt).FirstOrDefaultAsync(ct);
            (reason, until) = (joined < account.CreatedAt.AddDays(-1) ? UnlimitedReason.Welcome : UnlimitedReason.Newcomer, account.WelcomeUntilUtc);
        }

        return new Scene(userId, rules, account, now, today, zone, reason, until);
    }

    private async Task<(string Zone, DateOnly Today)> LocalNowAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        string zone = await _db.UserProfileStats.AsNoTracking().Where(s => s.UserId == userId).Select(s => s.TimeZoneId).FirstOrDefaultAsync(ct)
            ?? UserProfileStats.DefaultTimeZoneId;
        return (zone, _calculator.ResolveLocalDate(now, zone));
    }

    private void Write(Scene scene, int amount, EnergyReason reason, string key, Guid? lessonId = null, DateOnly? day = null, string? note = null)
    {
        scene.Account.Balance += amount;
        Touch(scene.Account, scene.Now);
        _db.EnergyTransactions.Add(new EnergyTransaction
        {
            UserId = scene.UserId,
            Amount = amount,
            BalanceAfter = scene.Account.Balance,
            Reason = reason,
            LessonId = lessonId,
            DateLocal = day ?? scene.Today,
            IdempotencyKey = key,
            Note = note is { Length: > 300 } ? note[..300] : note,
            CreatedAt = scene.Now,
            UpdatedAt = scene.Now
        });
    }

    private static void Touch(EnergyAccount account, DateTime now)
    {
        account.RowVersion++;
        account.MarkUpdated(now);
    }

    private Task<EnergyTransaction?> FindAsync(string key, CancellationToken ct) =>
        _db.EnergyTransactions.AsNoTracking().FirstOrDefaultAsync(t => t.IdempotencyKey == key, ct);

    private Task<int> CountTodayAsync(Scene scene, EnergyReason reason, CancellationToken ct) =>
        _db.EnergyTransactions.CountAsync(t => t.UserId == scene.UserId && t.Reason == reason && t.DateLocal == scene.Today, ct);

    private async Task<Guid?> KnownLessonAsync(Guid? lessonId, CancellationToken ct) =>
        lessonId is { } id && await _db.Lessons.AsNoTracking().AnyAsync(l => l.Id == id, ct) ? id : null;

    /// <summary>Đã học xong trước lúc đó, hoặc đã trả cho bài này rồi mà chưa được hoàn.</summary>
    private async Task<bool> IsFreeLessonAsync(Guid userId, Guid lessonId, DateTime at, CancellationToken ct)
    {
        if (await _db.LessonAttempts.AsNoTracking().AnyAsync(a => a.UserId == userId && a.LessonId == lessonId && a.IsPassed && a.CompletedAt <= at, ct)) return true;
        var reasons = await _db.EnergyTransactions.AsNoTracking().Where(t => t.UserId == userId && t.LessonId == lessonId
            && (t.Reason == EnergyReason.LessonStart || t.Reason == EnergyReason.LessonRefund)).Select(t => t.Reason).ToListAsync(ct);
        return reasons.Count(r => r == EnergyReason.LessonStart) > reasons.Count(r => r == EnergyReason.LessonRefund);
    }

    private DateOnly LocalDate(Scene scene, DateTime atUtc) => _calculator.ResolveLocalDate(Clamp(atUtc, scene.Now), scene.TimeZoneId);

    /// <summary>Đồng hồ điện thoại chạy sai thì kéo về khoảng tin được.</summary>
    private static DateTime Clamp(DateTime atUtc, DateTime now)
    {
        var at = DateTime.SpecifyKind(atUtc, DateTimeKind.Utc);
        return at > now ? now : at < now.AddDays(-OfflineDaysAccepted) ? now.AddDays(-OfflineDaysAccepted) : at;
    }

    private async Task<EnergyDto> ToDtoAsync(Scene scene, CancellationToken ct)
    {
        var today = await _db.EnergyTransactions.AsNoTracking()
            .Where(t => t.UserId == scene.UserId && t.DateLocal == scene.Today && (t.Reason == EnergyReason.PracticeReward || t.Reason == EnergyReason.ShopRefill))
            .Select(t => t.Reason).ToListAsync(ct);

        // Bài đã trả mà chưa xong: app cần biết để vào lại không trừ nữa, kể cả lúc mất mạng
        var moves = await _db.EnergyTransactions.AsNoTracking()
            .Where(t => t.UserId == scene.UserId && t.LessonId != null && (t.Reason == EnergyReason.LessonStart || t.Reason == EnergyReason.LessonRefund)
                && !_db.LessonAttempts.Any(a => a.UserId == scene.UserId && a.LessonId == t.LessonId && a.IsPassed))
            .Select(t => new { Lesson = t.LessonId!.Value, t.Reason }).ToListAsync(ct);
        var open = moves.GroupBy(m => m.Lesson)
            .Where(g => g.Count(m => m.Reason == EnergyReason.LessonStart) > g.Count(m => m.Reason == EnergyReason.LessonRefund)).Select(g => g.Key).ToList();

        var rules = scene.Rules;
        return new EnergyDto(rules.Enabled, scene.Account.Balance, rules.Max, rules.LessonCost, scene.Unlimited, scene.UnlimitedUntilUtc,
            EnergyMath.NextRefillUtc(scene.Now, scene.TimeZoneId, scene.Account.RefilledOn), scene.Account.RefilledOn,
            rules.PracticeReward, Math.Max(0, rules.PracticeRewardsPerDay - today.Count(r => r == EnergyReason.PracticeReward)),
            rules.RefillCoins, rules.RefillGems, Math.Max(0, rules.RefillsPerDay - today.Count(r => r == EnergyReason.ShopRefill)),
            rules, open, scene.Now);
    }

    /// <summary>Công tắc tổng đang tắt: app ẩn bình và mọi bài đều mở.</summary>
    private EnergyDto Off(EnergyRules rules) => new(false, rules.Max, rules.Max, 0, UnlimitedReason.None, null, _clock.UtcNow.Date.AddDays(1),
        DateOnly.FromDateTime(_clock.UtcNow), 0, 0, 0, 0, 0, rules, [], _clock.UtcNow);
}
