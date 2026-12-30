using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Services;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public interface ILessonProgressService
{
    Task<Result<LessonAttemptResultDto>> SubmitAttemptAsync(
        Guid userId,
        SubmitLessonAttemptRequest request,
        CancellationToken ct = default);

    Task<UserProfileStats> GetOrCreateStatsAsync(Guid userId, CancellationToken ct = default);
    Task<bool> IsHeartsEnabledAsync(CancellationToken ct = default);
}

/// <summary>
/// Nguồn sự thật phía server cho tiến độ học, XP chống gian lận, Streak theo múi giờ và Thành tích.
/// Dùng chung cho cả ProgressController (online) và SyncController (offline sync).
/// </summary>
public sealed class LessonProgressService : ILessonProgressService
{
    private readonly AppDbContext _db;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;
    private readonly IEconomyService _economyService;
    private readonly IFriendEngagementService _friendEngagementService;
    private readonly ISeasonalEventService _seasonalEventService;
    private readonly ILeagueService _leagueService;
    private readonly IStreakService _streakService;
    private readonly IEnergyService _energy;
    private readonly IFeatureService _features;

    public LessonProgressService(
        AppDbContext db,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock,
        IEconomyService economyService,
        IFriendEngagementService friendEngagementService,
        ISeasonalEventService seasonalEventService,
        ILeagueService leagueService,
        IStreakService streakService,
        IEnergyService energy,
        IFeatureService features)
    {
        _db = db;
        _xpCalculator = xpCalculator;
        _clock = clock;
        _economyService = economyService;
        _friendEngagementService = friendEngagementService;
        _seasonalEventService = seasonalEventService;
        _leagueService = leagueService;
        _streakService = streakService;
        _energy = energy;
        _features = features;
    }

    public async Task<Result<LessonAttemptResultDto>> SubmitAttemptAsync(
        Guid userId,
        SubmitLessonAttemptRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;

        // 1. Kiểm tra idempotency theo AttemptId do client sinh
        var existingAttempt = await _db.LessonAttempts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == request.AttemptId, ct);

        var stats = await GetOrCreateStatsAsync(userId, ct);
        var todayLocal = _xpCalculator.ResolveLocalDate(now, stats.TimeZoneId);

        if (existingAttempt is not null)
        {
            if (existingAttempt.UserId != userId)
            {
                return Result<LessonAttemptResultDto>.Failure("ATTEMPT_ID_CONFLICT", "AttemptId đã thuộc về người dùng khác.");
            }

            var existingTodayXp = await _db.DailyActivities
                .AsNoTracking()
                .Where(d => d.UserId == userId && d.ActivityDateLocal == todayLocal)
                .Select(d => d.XpEarned)
                .FirstOrDefaultAsync(ct);

            double acc = existingAttempt.TotalQuestions > 0
                ? Math.Round((double)existingAttempt.CorrectCount / existingAttempt.TotalQuestions * 100.0, 1)
                : 0;

            return Result<LessonAttemptResultDto>.Success(new LessonAttemptResultDto(
                AttemptId: existingAttempt.Id,
                LessonId: existingAttempt.LessonId,
                IsDuplicate: true,
                IsPassed: existingAttempt.IsPassed,
                AccuracyPercent: acc,
                XpAwarded: existingAttempt.XpAwarded,
                HitDailyLessonCap: false,
                TotalXp: stats.TotalXp,
                TodayXp: existingTodayXp,
                DailyGoalXp: stats.DailyGoalXp,
                CurrentStreak: await _streakService.GetEffectiveAsync(stats, ct),
                LongestStreak: stats.LongestStreak,
                NewlyUnlockedAchievements: Array.Empty<UnlockedAchievementDto>()));
        }

        // 2. Xác thực bài học tồn tại và đã Published (chống gửi attempt cho bài Draft / không tồn tại)
        var lesson = await _db.Lessons
            .AsNoTracking()
            .Include(l => l.Unit)
            .ThenInclude(u => u!.Course)
            .FirstOrDefaultAsync(l =>
                l.Id == request.LessonId &&
                l.Status == ContentStatus.Published &&
                l.Unit != null && l.Unit.Status == ContentStatus.Published &&
                l.Unit.Course != null && l.Unit.Course.Status == ContentStatus.Published, ct);

        if (lesson is null)
        {
            return Result<LessonAttemptResultDto>.Failure("LESSON_NOT_FOUND", "Bài học không tồn tại hoặc chưa được xuất bản.");
        }

        // 3. Chống gian lận: kiểm tra thời gian hoàn thành bất thường (tối thiểu 1 giây/câu nếu > 3 câu)
        int completedUtcOffsetCheck = request.DurationSeconds;
        if (request.TotalQuestions >= 4 && completedUtcOffsetCheck < 3)
        {
            return Result<LessonAttemptResultDto>.Failure("INVALID_DURATION", "Thời gian hoàn thành bài học bất thường.");
        }

        // Bài học offline tính vào NGÀY ĐÃ HỌC. Chỉ lùi tối đa 14 ngày để đồng hồ máy không bịa được lịch sử xa.
        var completedAtUtc = request.CompletedAtUtc is { } sent
            ? (sent.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(sent, DateTimeKind.Utc) : sent.ToUniversalTime())
            : now;
        if (completedAtUtc > now.AddMinutes(5)) completedAtUtc = now;
        if (completedAtUtc < now.AddDays(-14)) completedAtUtc = now.AddDays(-14);
        var studyDate = _xpCalculator.ResolveLocalDate(completedAtUtc, stats.TimeZoneId);

        // 4. Đọc trần XP mỗi bài mỗi ngày từ AppSettings (mặc định 40)
        int dailyLessonCap = await GetIntSettingAsync("dailyXpCapPerLesson", XpStreakCalculator.DefaultDailyLessonXpCap, ct);

        var startOfLocalDayUtc = completedAtUtc.Date.AddHours(-14); // Biên an toàn để lọc trong ngày
        var recentLessonAttempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.LessonId == lesson.Id && a.CompletedAt >= startOfLocalDayUtc)
            .Select(a => new { a.CompletedAt, a.XpAwarded })
            .ToListAsync(ct);

        int xpAlreadyEarnedForLessonToday = recentLessonAttempts
            .Where(a => _xpCalculator.ResolveLocalDate(a.CompletedAt, stats.TimeZoneId) == studyDate)
            .Sum(a => a.XpAwarded);

        // 5. Server tự tính XP (client không thể tự khai báo XP)
        var xpCalc = _xpCalculator.CalculateLessonXp(
            lesson.XpReward,
            request.TotalQuestions,
            request.CorrectCount,
            xpAlreadyEarnedForLessonToday,
            dailyLessonCap);

        // Không tin số máy khách gửi: không thể đọc nhiều hơn số câu nói có trong bài
        int spoken = request.SpokenCount <= 0 ? 0 : Math.Min(request.SpokenCount,
            await _db.Exercises.CountAsync(e => e.LessonId == lesson.Id && e.Type == ExerciseType.Speaking, ct));

        var attempt = new LessonAttempt
        {
            SpokenCount = spoken,
            Id = request.AttemptId,
            UserId = userId,
            LessonId = lesson.Id,
            TotalQuestions = request.TotalQuestions,
            CorrectCount = request.CorrectCount,
            WrongCount = request.WrongCount,
            DurationSeconds = request.DurationSeconds,
            XpAwarded = xpCalc.XpAwarded,
            IsPassed = xpCalc.IsPassed,
            CompletedAt = completedAtUtc,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.LessonAttempts.Add(attempt);
        await RecordMistakesAsync(userId, lesson, request.MissedExerciseIds, now, ct);

        // 6. Cập nhật UserProfileStats & DailyActivity
        var activity = await _db.DailyActivities
            .FirstOrDefaultAsync(d => d.UserId == userId && d.ActivityDateLocal == studyDate, ct);

        if (activity is null)
        {
            activity = new DailyActivity
            {
                UserId = userId,
                ActivityDateLocal = studyDate,
                XpEarned = 0,
                LessonsCompleted = 0,
                CardsReviewed = 0,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.DailyActivities.Add(activity);
        }

        int todayXpBefore = activity.XpEarned;
        var streak = new StudyStreakResult(stats.CurrentStreak, stats.CurrentStreak, FreezeUsed: false);

        if (xpCalc.IsPassed)
        {
            activity.LessonsCompleted += 1;
        }

        if (xpCalc.XpAwarded > 0)
        {
            activity.XpEarned += xpCalc.XpAwarded;
            stats.TotalXp += xpCalc.XpAwarded;

            streak = await _streakService.RecordStudyAsync(stats, studyDate, now, ct);
        }

        activity.MarkUpdated(now);
        stats.MarkUpdated(now);

        // Cập nhật LastActiveAt của user
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user is not null)
        {
            user.LastActiveAt = now;
        }

        await _db.SaveChangesAsync(ct);

        // 6.5 GĐ9 & GĐ10: Cập nhật Friend Streak, Friends Quest tuần và Sự kiện theo mùa đang mở
        int eventDrop = 0;
        if (xpCalc.XpAwarded > 0)
        {
            await _friendEngagementService.RecordStudyForFriendStreaksAndQuestsAsync(
                userId, todayLocal, xpCalc.XpAwarded, ct);

            eventDrop = await _seasonalEventService.RecordActivityForActiveEventsAsync(
                userId,
                speakingDelta: attempt.SpokenCount,
                lessonsDelta: xpCalc.IsPassed ? 1 : 0,
                xpDelta: xpCalc.XpAwarded,
                perfectLessonsDelta: (xpCalc.IsPassed && request.WrongCount == 0 && request.TotalQuestions > 0) ? 1 : 0,
                ct: ct);

            await _leagueService.RecordWeeklyXpAndCheckAnomalyAsync(userId, xpCalc.XpAwarded, ct);
        }

        // 7. Đánh giá và mở khóa thành tích mới
        var newlyUnlocked = await EvaluateAndUnlockAchievementsAsync(userId, stats, now, ct);

        // 8. Thưởng kinh tế phía server (idempotent + sổ cái bất biến + trần xu/ngày)
        var (coinsAwarded, gemsAwarded) = await AwardEconomyRewardsAsync(
            userId,
            attempt,
            studyDate,
            todayXpBefore,
            activity.XpEarned,
            stats.DailyGoalXp,
            streak,
            newlyUnlocked,
            ct);

        var result = new LessonAttemptResultDto(
            AttemptId: attempt.Id,
            LessonId: attempt.LessonId,
            IsDuplicate: false,
            IsPassed: attempt.IsPassed,
            AccuracyPercent: xpCalc.AccuracyPercent,
            XpAwarded: attempt.XpAwarded,
            HitDailyLessonCap: xpCalc.HitDailyLessonCap,
            TotalXp: stats.TotalXp,
            TodayXp: studyDate == todayLocal
                ? activity.XpEarned
                : await _db.DailyActivities.AsNoTracking()
                    .Where(d => d.UserId == userId && d.ActivityDateLocal == todayLocal)
                    .Select(d => d.XpEarned).FirstOrDefaultAsync(ct),
            DailyGoalXp: stats.DailyGoalXp,
            CurrentStreak: await _streakService.GetEffectiveAsync(stats, ct),
            LongestStreak: stats.LongestStreak,
            NewlyUnlockedAchievements: newlyUnlocked,
            CoinsAwarded: coinsAwarded,
            GemsAwarded: gemsAwarded,
            StreakFreezeUsed: streak.FreezeUsed,
            EventCurrencyGained: eventDrop,
            EventCurrencyName: eventDrop > 0 ? await TopEventCurrencyNameAsync(now, ct) : null);

        // Gọi sau cùng vì bên đó mở giao dịch riêng
        int energy = await _energy.RewardComboAsync(userId, attempt.Id, attempt.LessonId, request.EnergyWon, attempt.CorrectCount, ct);
        return Result<LessonAttemptResultDto>.Success(result with { EnergyAwarded = energy });
    }

    /// <summary>
    /// Câu sai trong bài học cũng vào Sổ lỗi sai, như câu sai ở phiên luyện tập. App cũ không gửi danh sách này thì không ghi gì, như trước.
    /// Lưu chung một lần với lượt học nên gửi lại không bị đếm hai lần.
    /// </summary>
    private async Task RecordMistakesAsync(Guid userId, Lesson lesson, IReadOnlyList<Guid>? missed, DateTime now, CancellationToken ct)
    {
        if (missed is not { Count: > 0 }) return;
        var ids = missed.Distinct().Take(200).ToList();
        var exercises = await _db.Exercises.AsNoTracking()
            .Where(e => e.LessonId == lesson.Id && ids.Contains(e.Id))
            .Select(e => new { e.Id, e.Type })
            .ToListAsync(ct);
        var tags = await _db.ExerciseTags.AsNoTracking()
            .Where(t => ids.Contains(t.ExerciseId))
            .Select(t => new { t.ExerciseId, t.Skill, t.Topic })
            .ToDictionaryAsync(t => t.ExerciseId, ct);
        var known = await _db.UserMistakes
            .Where(m => m.UserId == userId && ids.Contains(m.ExerciseId))
            .ToDictionaryAsync(m => m.ExerciseId, ct);

        foreach (var exercise in exercises)
        {
            if (!known.TryGetValue(exercise.Id, out var mistake))
            {
                var tag = tags.GetValueOrDefault(exercise.Id);
                string topic = tag?.Topic ?? lesson.Unit?.Title ?? "Tổng hợp";
                mistake = new UserMistake
                {
                    UserId = userId,
                    ExerciseId = exercise.Id,
                    Skill = tag?.Skill ?? PracticeSessionSelector.InferSkillFromExerciseType(exercise.Type),
                    Topic = topic.Length > 100 ? topic[..100] : topic,
                    CreatedAt = now
                };
                _db.UserMistakes.Add(mistake);
            }

            mistake.RecordWrong(now);
        }
    }

    private Task<string?> TopEventCurrencyNameAsync(DateTime now, CancellationToken ct) =>
        _db.SeasonalEvents.AsNoTracking()
            .Where(e => !e.IsEmergencyDisabled && e.Status != SeasonalEventStatus.Draft && e.StartsAtUtc <= now && e.EndsAtUtc > now)
            .OrderByDescending(e => e.Priority)
            .Select(e => (string?)e.CurrencyName)
            .FirstOrDefaultAsync(ct);

    public async Task<UserProfileStats> GetOrCreateStatsAsync(Guid userId, CancellationToken ct = default)
    {
        var stats = await _db.UserProfileStats.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (stats is not null)
        {
            return stats;
        }

        var now = _clock.UtcNow;
        stats = new UserProfileStats
        {
            UserId = userId,
            DailyGoalXp = UserProfileStats.DefaultDailyGoalXp,
            TimeZoneId = UserProfileStats.DefaultTimeZoneId,
            HeartsCurrent = UserProfileStats.DefaultMaxHearts,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserProfileStats.Add(stats);
        await _db.SaveChangesAsync(ct);
        return stats;
    }

    public Task<bool> IsHeartsEnabledAsync(CancellationToken ct = default) => _features.IsOnAsync(FeatureCodes.Hearts, null, ct);

    private async Task<int> GetIntSettingAsync(string key, int fallback, CancellationToken ct)
    {
        var raw = await _db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == key)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);

        return int.TryParse(raw?.Trim(), out int val) && val > 0 ? val : fallback;
    }

    private async Task<IReadOnlyList<UnlockedAchievementDto>> EvaluateAndUnlockAchievementsAsync(
        Guid userId,
        UserProfileStats stats,
        DateTime now,
        CancellationToken ct)
    {
        var activeAchievements = await _db.Achievements
            .AsNoTracking()
            .Where(a => a.IsActive)
            .ToListAsync(ct);

        if (activeAchievements.Count == 0)
        {
            return Array.Empty<UnlockedAchievementDto>();
        }

        var alreadyUnlockedIds = (await _db.UserAchievements
            .AsNoTracking()
            .Where(ua => ua.UserId == userId)
            .Select(ua => ua.AchievementId)
            .ToListAsync(ct)).ToHashSet();

        var candidates = activeAchievements.Where(a => !alreadyUnlockedIds.Contains(a.Id)).ToList();
        if (candidates.Count == 0)
        {
            return Array.Empty<UnlockedAchievementDto>();
        }

        int lessonsCompleted = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);

        int perfectLessons = await _db.LessonAttempts
            .AsNoTracking()
            .CountAsync(a => a.UserId == userId && a.TotalQuestions > 0 && a.CorrectCount == a.TotalQuestions, ct);

        int cardsReviewed = await _db.ReviewLogs
            .AsNoTracking()
            .CountAsync(r => r.UserId == userId, ct);

        var unlocked = new List<UnlockedAchievementDto>();

        foreach (var achievement in candidates)
        {
            int currentValue = achievement.RuleType switch
            {
                AchievementRuleType.LessonsCompleted => lessonsCompleted,
                AchievementRuleType.TotalXp => stats.TotalXp,
                AchievementRuleType.StreakDays => Math.Max(stats.CurrentStreak, stats.LongestStreak),
                AchievementRuleType.PerfectLessons => perfectLessons,
                AchievementRuleType.CardsReviewed => cardsReviewed,
                _ => 0
            };

            if (currentValue >= achievement.Threshold)
            {
                _db.UserAchievements.Add(new UserAchievement
                {
                    UserId = userId,
                    AchievementId = achievement.Id,
                    UnlockedAt = now,
                    CreatedAt = now,
                    UpdatedAt = now
                });

                unlocked.Add(new UnlockedAchievementDto(
                    achievement.Id,
                    achievement.Code,
                    achievement.Title,
                    achievement.Description,
                    achievement.IconName,
                    now));
            }
        }

        if (unlocked.Count > 0)
        {
            await _db.SaveChangesAsync(ct);
        }

        return unlocked;
    }

    private async Task<(int CoinsAwarded, int GemsAwarded)> AwardEconomyRewardsAsync(
        Guid userId,
        LessonAttempt attempt,
        DateOnly todayLocal,
        int todayXpBefore,
        int todayXpAfter,
        int dailyGoalXp,
        StudyStreakResult streak,
        IReadOnlyList<UnlockedAchievementDto> newlyUnlocked,
        CancellationToken ct)
    {
        var formulas = await _economyService.GetFormulaSettingsAsync(ct);
        int totalCoins = 0;
        int totalGems = 0;

        // 1. Xu hoàn thành bài học (có bonus 100% và áp trần xu/ngày)
        if (attempt.IsPassed)
        {
            var coinCalc = EconomyRewardCalculator.CalculateLessonCoins(
                attempt.IsPassed,
                attempt.TotalQuestions,
                attempt.CorrectCount,
                coinsAlreadyEarnedToday: 0,
                settings: formulas);

            int requestedCoins = coinCalc.BaseCoins + coinCalc.PerfectBonusCoins;
            if (requestedCoins > 0)
            {
                var creditRes = await _economyService.CreditAsync(
                    userId,
                    CurrencyType.Coin,
                    requestedCoins,
                    coinCalc.PerfectBonusCoins > 0
                        ? WalletTransactionReason.PerfectLessonBonus
                        : WalletTransactionReason.LessonCompleted,
                    idempotencyKey: $"lesson_coins:{attempt.Id:N}",
                    referenceId: attempt.LessonId.ToString(),
                    note: coinCalc.PerfectBonusCoins > 0 ? "Hoàn thành bài học (100% chính xác)" : "Hoàn thành bài học",
                    enforceDailyCoinCap: true,
                    ct: ct);

                if (creditRes.IsSuccess && creditRes.Value is not null)
                {
                    totalCoins += creditRes.Value.Amount;
                }
            }
        }

        // 2. Xu thưởng đạt mục tiêu ngày lần đầu trong ngày
        if (dailyGoalXp > 0 && todayXpBefore < dailyGoalXp && todayXpAfter >= dailyGoalXp && formulas.DailyGoalCoins > 0)
        {
            var goalRes = await _economyService.CreditAsync(
                userId,
                CurrencyType.Coin,
                formulas.DailyGoalCoins,
                WalletTransactionReason.DailyGoalReached,
                idempotencyKey: $"daily_goal_coins:{userId:N}:{todayLocal:yyyyMMdd}",
                referenceId: todayLocal.ToString("yyyy-MM-dd"),
                note: $"Đạt mục tiêu {dailyGoalXp} XP ngày {todayLocal:dd/MM}",
                enforceDailyCoinCap: true,
                ct: ct);

            if (goalRes.IsSuccess && goalRes.Value is not null)
            {
                totalCoins += goalRes.Value.Amount;
            }
        }

        // 3. Thưởng mốc chuỗi ngày (dùng chung với luyện tập)
        var (streakCoins, streakGems) = await _streakService.AwardMilestoneAsync(userId, streak, todayLocal, ct);
        totalCoins += streakCoins;
        totalGems += streakGems;

        // 4. Kim cương thưởng mở khóa thành tích mới
        if (formulas.AchievementUnlockGems > 0)
        {
            foreach (var achievement in newlyUnlocked)
            {
                var achGemRes = await _economyService.CreditAsync(
                    userId,
                    CurrencyType.Gem,
                    formulas.AchievementUnlockGems,
                    WalletTransactionReason.AchievementUnlocked,
                    idempotencyKey: $"achievement_gems:{userId:N}:{achievement.AchievementId:N}",
                    referenceId: achievement.Code,
                    note: $"Mở khóa huy hiệu: {achievement.Title}",
                    enforceDailyCoinCap: false,
                    ct: ct);

                if (achGemRes.IsSuccess && achGemRes.Value is not null)
                {
                    totalGems += achGemRes.Value.Amount;
                }
            }
        }

        return (totalCoins, totalGems);
    }
}
