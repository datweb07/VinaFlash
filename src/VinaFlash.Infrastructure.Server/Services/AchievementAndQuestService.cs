using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class AchievementAndQuestService : IAchievementAndQuestService
{
    private readonly AppDbContext _db;
    private readonly ILessonProgressService _progressService;
    private readonly IEconomyService _economyService;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;

    public AchievementAndQuestService(
        AppDbContext db,
        ILessonProgressService progressService,
        IEconomyService economyService,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock)
    {
        _db = db;
        _progressService = progressService;
        _economyService = economyService;
        _xpCalculator = xpCalculator;
        _clock = clock;
    }

    public async Task<IReadOnlyList<Achievement2Dto>> GetAchievementsV2Async(Guid userId, CancellationToken ct = default)
    {
        var metrics = await SyncAchievementsAndEmitEventsAsync(userId, ct);

        var definitions = await _db.Achievements
            .AsNoTracking()
            .Where(a => a.IsActive)
            .OrderByDescending(a => a.Kind)
            .ThenBy(a => a.RuleType)
            .ThenBy(a => a.Threshold)
            .ToListAsync(ct);

        var userMap = await _db.UserAchievements
            .AsNoTracking()
            .Where(ua => ua.UserId == userId)
            .ToDictionaryAsync(ua => ua.AchievementId, ct);

        var result = new List<Achievement2Dto>(definitions.Count);
        foreach (var def in definitions)
        {
            userMap.TryGetValue(def.Id, out var ua);
            int currentValue = AchievementRuleEngine.EvaluateMetric(def.RuleType, metrics);
            var achievedTier = ua?.AchievedTier ?? MedalTier.None;
            var claimedTier = ua?.ClaimedTier ?? MedalTier.None;
            int nextThreshold = AchievementRuleEngine.ResolveNextThreshold(def, achievedTier);

            result.Add(new Achievement2Dto(
                Id: def.Id,
                Code: def.Code,
                Title: def.Title,
                Description: def.Description,
                IconName: def.IconName,
                Kind: def.Kind,
                Rarity: def.Rarity,
                RuleType: def.RuleType,
                CurrentValue: currentValue,
                NextThreshold: nextThreshold,
                AchievedTier: achievedTier,
                ClaimedTier: claimedTier,
                IsUnlocked: ua is not null && achievedTier != MedalTier.None,
                CanClaim: AchievementRuleEngine.CanClaimAchievement(ua),
                RewardCoins: def.RewardCoins,
                RewardGems: def.RewardGems,
                RewardItemCode: def.RewardItemCode,
                UnlockedAtUtc: ua?.UnlockedAt));
        }

        return result;
    }

    public async Task<Result<ClaimRewardResponseDto>> ClaimAchievementRewardAsync(
        Guid userId,
        Guid achievementId,
        CancellationToken ct = default)
    {
        await SyncAchievementsAndEmitEventsAsync(userId, ct);

        var def = await _db.Achievements
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == achievementId && a.IsActive, ct);

        if (def is null)
        {
            return Result<ClaimRewardResponseDto>.Failure("ACHIEVEMENT_NOT_FOUND", "Thành tích không tồn tại.");
        }

        var ua = await _db.UserAchievements
            .FirstOrDefaultAsync(x => x.UserId == userId && x.AchievementId == achievementId, ct);

        if (ua is null || ua.AchievedTier == MedalTier.None)
        {
            return Result<ClaimRewardResponseDto>.Failure("ACHIEVEMENT_NOT_UNLOCKED", "Bạn chưa đạt điều kiện để nhận thưởng thành tích này.");
        }

        if (!AchievementRuleEngine.CanClaimAchievement(ua))
        {
            var currentWallet = await _economyService.GetWalletAsync(userId, ct);
            return Result<ClaimRewardResponseDto>.Success(new ClaimRewardResponseDto(
                IsAlreadyClaimed: true,
                Title: def.Title,
                CoinsAwarded: 0,
                GemsAwarded: 0,
                ItemCodeAwarded: null,
                ClaimedTier: ua.ClaimedTier,
                Wallet: currentWallet));
        }

        int tiersToClaim = Math.Max(1, (int)ua.AchievedTier - (int)ua.ClaimedTier);
        int coinsToAward = def.RewardCoins * tiersToClaim;
        int gemsToAward = def.RewardGems * tiersToClaim;
        string claimKeyBase = $"claim_ach:{userId:N}:{achievementId:N}:{(int)ua.AchievedTier}";

        int coinsCredited = 0;
        if (coinsToAward > 0)
        {
            var coinRes = await _economyService.CreditAsync(
                userId, CurrencyType.Coin, coinsToAward, WalletTransactionReason.AchievementUnlocked,
                idempotencyKey: $"{claimKeyBase}:coin", referenceId: def.Code,
                note: $"Nhận thưởng {def.Title} (bậc {ua.AchievedTier})",
                enforceDailyCoinCap: false, ct: ct);
            if (coinRes.IsSuccess && coinRes.Value is not null)
            {
                coinsCredited = coinRes.Value.Amount;
            }
        }

        int gemsCredited = 0;
        if (gemsToAward > 0)
        {
            var gemRes = await _economyService.CreditAsync(
                userId, CurrencyType.Gem, gemsToAward, WalletTransactionReason.AchievementUnlocked,
                idempotencyKey: $"{claimKeyBase}:gem", referenceId: def.Code,
                note: $"Nhận thưởng {def.Title} (bậc {ua.AchievedTier})",
                enforceDailyCoinCap: false, ct: ct);
            if (gemRes.IsSuccess && gemRes.Value is not null)
            {
                gemsCredited = gemRes.Value.Amount;
            }
        }

        var now = _clock.UtcNow;
        ua.ClaimedTier = ua.AchievedTier;
        ua.IsRewardClaimed = true;
        ua.ClaimedAtUtc = now;
        ua.MarkUpdated(now);
        await _db.SaveChangesAsync(ct);

        var updatedWallet = await _economyService.GetWalletAsync(userId, ct);
        return Result<ClaimRewardResponseDto>.Success(new ClaimRewardResponseDto(
            IsAlreadyClaimed: false,
            Title: def.Title,
            CoinsAwarded: coinsCredited,
            GemsAwarded: gemsCredited,
            ItemCodeAwarded: def.RewardItemCode,
            ClaimedTier: ua.ClaimedTier,
            Wallet: updatedWallet));
    }

    public async Task<IReadOnlyList<QuestProgressDto>> GetQuestsAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);
        var todayLocal = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);

        var definitions = await _db.QuestDefinitions
            .AsNoTracking()
            .Where(q => q.IsActive)
            .OrderBy(q => q.Period)
            .ThenBy(q => q.SortOrder)
            .ToListAsync(ct);

        // Chỉ giao 3 nhiệm vụ ngày trong kho; tuần và tháng giữ nguyên
        // Không giao nhiệm vụ nói khi người học đã tắt micro, hoặc chưa bài nào có câu luyện nói
        bool canSpeak = !stats.SpeakingDisabled && await _db.Exercises.AnyAsync(e =>
            e.Type == ExerciseType.Speaking && e.Lesson!.Status == ContentStatus.Published, ct);

        definitions = DailyQuestSelector.Pick(userId, todayLocal, definitions.Where(q =>
                canSpeak || q.RuleType != AchievementRuleType.SpeakingExercisesCompleted))
            .Concat(definitions.Where(q => q.Period != QuestPeriod.Daily))
            .ToList();

        var periodKeys = new Dictionary<QuestPeriod, string>
        {
            [QuestPeriod.Daily] = AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Daily, todayLocal),
            [QuestPeriod.Weekly] = AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Weekly, todayLocal),
            [QuestPeriod.Monthly] = AchievementRuleEngine.ResolvePeriodKey(QuestPeriod.Monthly, todayLocal)
        };

        var keyValues = periodKeys.Values.ToHashSet();
        var claimedMap = await _db.UserQuestProgresses
            .AsNoTracking()
            .Where(p => p.UserId == userId && keyValues.Contains(p.PeriodKey))
            .ToDictionaryAsync(p => (p.QuestDefinitionId, p.PeriodKey), ct);

        var periodMetrics = await ComputePeriodMetricsAsync(userId, stats.TimeZoneId, todayLocal, ct);

        var list = new List<QuestProgressDto>(definitions.Count);
        foreach (var q in definitions)
        {
            string pKey = periodKeys[q.Period];
            int current = EvaluateQuestMetric(q.RuleType, periodMetrics[q.Period]);
            bool completed = current >= q.TargetValue;
            bool claimed = claimedMap.TryGetValue((q.Id, pKey), out var prog) && prog.IsClaimed;

            list.Add(new QuestProgressDto(
                QuestId: q.Id,
                Code: q.Code,
                Title: q.Title,
                Description: q.Description,
                Period: q.Period,
                PeriodKey: pKey,
                CurrentValue: Math.Min(current, q.TargetValue),
                TargetValue: q.TargetValue,
                IsCompleted: completed,
                IsClaimed: claimed,
                CanClaim: completed && !claimed,
                RewardCoins: q.RewardCoins,
                RewardGems: q.RewardGems,
                RewardItemCode: q.RewardItemCode));
        }

        return list;
    }

    public async Task<Result<ClaimRewardResponseDto>> ClaimQuestRewardAsync(
        Guid userId,
        Guid questId,
        CancellationToken ct = default)
    {
        var quests = await GetQuestsAsync(userId, ct);
        var quest = quests.FirstOrDefault(q => q.QuestId == questId);
        if (quest is null)
        {
            return Result<ClaimRewardResponseDto>.Failure("QUEST_NOT_FOUND", "Nhiệm vụ không tồn tại.");
        }

        if (!quest.IsCompleted)
        {
            return Result<ClaimRewardResponseDto>.Failure("QUEST_NOT_COMPLETED", "Bạn chưa hoàn thành mục tiêu của nhiệm vụ này.");
        }

        if (quest.IsClaimed)
        {
            var walletNow = await _economyService.GetWalletAsync(userId, ct);
            return Result<ClaimRewardResponseDto>.Success(new ClaimRewardResponseDto(
                IsAlreadyClaimed: true,
                Title: quest.Title,
                CoinsAwarded: 0,
                GemsAwarded: 0,
                ItemCodeAwarded: null,
                ClaimedTier: null,
                Wallet: walletNow));
        }

        string claimKeyBase = $"claim_quest:{userId:N}:{questId:N}:{quest.PeriodKey}";
        int coinsCredited = 0;
        if (quest.RewardCoins > 0)
        {
            var cRes = await _economyService.CreditAsync(
                userId, CurrencyType.Coin, quest.RewardCoins, WalletTransactionReason.QuestReward,
                idempotencyKey: $"{claimKeyBase}:coin", referenceId: quest.Code,
                note: $"Hoàn thành nhiệm vụ: {quest.Title}", enforceDailyCoinCap: false, ct: ct);
            if (cRes.IsSuccess && cRes.Value is not null) coinsCredited = cRes.Value.Amount;
        }

        int gemsCredited = 0;
        if (quest.RewardGems > 0)
        {
            var gRes = await _economyService.CreditAsync(
                userId, CurrencyType.Gem, quest.RewardGems, WalletTransactionReason.QuestReward,
                idempotencyKey: $"{claimKeyBase}:gem", referenceId: quest.Code,
                note: $"Hoàn thành nhiệm vụ: {quest.Title}", enforceDailyCoinCap: false, ct: ct);
            if (gRes.IsSuccess && gRes.Value is not null) gemsCredited = gRes.Value.Amount;
        }

        var now = _clock.UtcNow;
        var existingProg = await _db.UserQuestProgresses
            .FirstOrDefaultAsync(p => p.UserId == userId && p.QuestDefinitionId == questId && p.PeriodKey == quest.PeriodKey, ct);

        if (existingProg is null)
        {
            _db.UserQuestProgresses.Add(new UserQuestProgress
            {
                UserId = userId,
                QuestDefinitionId = questId,
                PeriodKey = quest.PeriodKey,
                CurrentValue = quest.CurrentValue,
                IsCompleted = true,
                IsClaimed = true,
                ClaimedAtUtc = now,
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            existingProg.CurrentValue = quest.CurrentValue;
            existingProg.IsCompleted = true;
            existingProg.IsClaimed = true;
            existingProg.ClaimedAtUtc = now;
            existingProg.MarkUpdated(now);
        }

        await TryEmitActivityEventAsync(
            userId,
            ActivityEventType.QuestCompleted,
            dedupeKey: $"quest:{userId:N}:{quest.Code}:{quest.PeriodKey}",
            payload: new { quest.Code, quest.Title, quest.Period },
            now,
            ct);

        await _db.SaveChangesAsync(ct);

        var updatedWallet = await _economyService.GetWalletAsync(userId, ct);
        return Result<ClaimRewardResponseDto>.Success(new ClaimRewardResponseDto(
            IsAlreadyClaimed: false,
            Title: quest.Title,
            CoinsAwarded: coinsCredited,
            GemsAwarded: gemsCredited,
            ItemCodeAwarded: quest.RewardItemCode,
            ClaimedTier: null,
            Wallet: updatedWallet));
    }

    private async Task<UserAchievementMetrics> SyncAchievementsAndEmitEventsAsync(Guid userId, CancellationToken ct)
    {
        var stats = await _progressService.GetOrCreateStatsAsync(userId, ct);

        var attempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId)
            .OrderBy(a => a.CompletedAt)
            .Select(a => new { a.LessonId, a.IsPassed, a.TotalQuestions, a.CorrectCount })
            .ToListAsync(ct);

        int lessonsCompleted = attempts.Where(a => a.IsPassed).Select(a => a.LessonId).Distinct().Count();
        int perfectLessons = attempts.Count(a => a.TotalQuestions > 0 && a.CorrectCount == a.TotalQuestions);

        int maxConsecutivePerfect = 0, runningPerfect = 0;
        foreach (var a in attempts)
        {
            if (a.TotalQuestions > 0 && a.CorrectCount == a.TotalQuestions)
            {
                runningPerfect++;
                if (runningPerfect > maxConsecutivePerfect) maxConsecutivePerfect = runningPerfect;
            }
            else
            {
                runningPerfect = 0;
            }
        }

        int cardsReviewed = await _db.ReviewLogs.AsNoTracking().CountAsync(r => r.UserId == userId, ct);
        int practiceCount = await _db.PracticeSessionLogs.AsNoTracking().CountAsync(p => p.UserId == userId, ct);

        var metrics = new UserAchievementMetrics(
            LessonsCompleted: lessonsCompleted,
            TotalXp: stats.TotalXp,
            MaxStreakDays: Math.Max(stats.CurrentStreak, stats.LongestStreak),
            PerfectLessons: perfectLessons,
            CardsReviewed: cardsReviewed,
            ConsecutivePerfectLessons: maxConsecutivePerfect,
            SpeakingExercisesCompleted: await _db.LessonAttempts.AsNoTracking()
                .Where(a => a.UserId == userId).SumAsync(a => a.SpokenCount, ct),
            PracticeSessionsCompleted: practiceCount,
            FriendsCount: 0,
            EventsParticipated: 0);

        var activeDefs = await _db.Achievements.AsNoTracking().Where(a => a.IsActive).ToListAsync(ct);
        var existingMap = await _db.UserAchievements
            .Where(ua => ua.UserId == userId)
            .ToDictionaryAsync(ua => ua.AchievementId, ct);

        var changes = AchievementRuleEngine.EvaluateChanges(activeDefs, existingMap, metrics);
        if (changes.Count == 0)
        {
            return metrics;
        }

        var now = _clock.UtcNow;
        foreach (var change in changes)
        {
            if (change.IsFirstUnlock)
            {
                _db.UserAchievements.Add(new UserAchievement
                {
                    UserId = userId,
                    AchievementId = change.Achievement.Id,
                    UnlockedAt = now,
                    AchievedTier = change.NewTier,
                    ClaimedTier = MedalTier.None,
                    IsRewardClaimed = false,
                    CreatedAt = now,
                    UpdatedAt = now
                });
            }
            else if (existingMap.TryGetValue(change.Achievement.Id, out var existing))
            {
                existing.AchievedTier = change.NewTier;
                existing.IsRewardClaimed = false;
                existing.MarkUpdated(now);
            }

            // Mỗi lần mở khóa / nâng bậc -> tự động tạo ActivityEvent cho Feed cộng đồng (GĐ8)
            var eventType = change.Achievement.Kind == AchievementKind.Medal
                ? ActivityEventType.MedalTierUp
                : ActivityEventType.BadgeUnlocked;

            await TryEmitActivityEventAsync(
                userId,
                eventType,
                dedupeKey: $"ach:{userId:N}:{change.Achievement.Code}:{(int)change.NewTier}",
                payload: new
                {
                    change.Achievement.Code,
                    change.Achievement.Title,
                    Kind = change.Achievement.Kind.ToString(),
                    Tier = change.NewTier.ToString()
                },
                now,
                ct);
        }

        await _db.SaveChangesAsync(ct);
        return metrics;
    }

    private async Task TryEmitActivityEventAsync(
        Guid userId,
        ActivityEventType eventType,
        string dedupeKey,
        object payload,
        DateTime now,
        CancellationToken ct)
    {
        bool exists = await _db.ActivityEvents
            .AsNoTracking()
            .AnyAsync(e => e.DedupeKey == dedupeKey, ct);
        if (exists) return;

        var custom = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => c.UserId == userId)
            .Select(c => new { c.Visibility, c.ShowActivityOnFeed })
            .FirstOrDefaultAsync(ct);

        var visibility = custom is { ShowActivityOnFeed: true }
            ? custom.Visibility
            : ProfileVisibility.Private;

        _db.ActivityEvents.Add(new ActivityEvent
        {
            UserId = userId,
            EventType = eventType,
            PayloadJson = JsonSerializer.Serialize(payload),
            Visibility = visibility,
            DedupeKey = dedupeKey,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    private sealed record PeriodMetricSnapshot(int Xp, int Lessons, int PracticeSessions, int CardsReviewed, int PerfectLessons, int Spoken);

    private async Task<Dictionary<QuestPeriod, PeriodMetricSnapshot>> ComputePeriodMetricsAsync(
        Guid userId,
        string timeZoneId,
        DateOnly todayLocal,
        CancellationToken ct)
    {
        int daysFromMonday = ((int)todayLocal.DayOfWeek + 6) % 7;
        var weekStart = todayLocal.AddDays(-daysFromMonday);
        var monthStart = new DateOnly(todayLocal.Year, todayLocal.Month, 1);
        var earliestDate = weekStart < monthStart ? weekStart : monthStart;
        var earliestUtc = earliestDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-14);

        var activities = await _db.DailyActivities
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.ActivityDateLocal >= earliestDate)
            .ToListAsync(ct);

        var practiceDates = (await _db.PracticeSessionLogs
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.CompletedAtUtc >= earliestUtc)
            .Select(p => p.CompletedAtUtc)
            .ToListAsync(ct))
            .Select(dt => _xpCalculator.ResolveLocalDate(dt, timeZoneId))
            .ToList();

        var reviewDates = (await _db.ReviewLogs
            .AsNoTracking()
            .Where(r => r.UserId == userId && r.ReviewedAt >= earliestUtc)
            .Select(r => r.ReviewedAt)
            .ToListAsync(ct))
            .Select(dt => _xpCalculator.ResolveLocalDate(dt, timeZoneId))
            .ToList();

        var perfectDates = (await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.CompletedAt >= earliestUtc &&
                        a.TotalQuestions > 0 && a.CorrectCount == a.TotalQuestions)
            .Select(a => a.CompletedAt)
            .ToListAsync(ct))
            .Select(dt => _xpCalculator.ResolveLocalDate(dt, timeZoneId))
            .ToList();

        var spokenRows = (await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.CompletedAt >= earliestUtc && a.SpokenCount > 0)
            .Select(a => new { a.CompletedAt, a.SpokenCount })
            .ToListAsync(ct))
            .Select(a => (Date: _xpCalculator.ResolveLocalDate(a.CompletedAt, timeZoneId), a.SpokenCount))
            .ToList();

        PeriodMetricSnapshot BuildForRange(DateOnly startDate) => new(
            Xp: activities.Where(a => a.ActivityDateLocal >= startDate).Sum(a => a.XpEarned),
            Lessons: activities.Where(a => a.ActivityDateLocal >= startDate).Sum(a => a.LessonsCompleted),
            PracticeSessions: practiceDates.Count(d => d >= startDate),
            CardsReviewed: reviewDates.Count(d => d >= startDate),
            PerfectLessons: perfectDates.Count(d => d >= startDate),
            Spoken: spokenRows.Where(r => r.Date >= startDate).Sum(r => r.SpokenCount));

        return new Dictionary<QuestPeriod, PeriodMetricSnapshot>
        {
            [QuestPeriod.Daily] = BuildForRange(todayLocal),
            [QuestPeriod.Weekly] = BuildForRange(weekStart),
            [QuestPeriod.Monthly] = BuildForRange(monthStart)
        };
    }

    private static int EvaluateQuestMetric(AchievementRuleType ruleType, PeriodMetricSnapshot s) => ruleType switch
    {
        AchievementRuleType.TotalXp => s.Xp,
        AchievementRuleType.LessonsCompleted => s.Lessons,
        AchievementRuleType.PracticeSessionsCompleted => s.PracticeSessions,
        AchievementRuleType.CardsReviewed => s.CardsReviewed,
        AchievementRuleType.PerfectLessons => s.PerfectLessons,
        AchievementRuleType.SpeakingExercisesCompleted => s.Spoken,
        _ => 0
    };
}
