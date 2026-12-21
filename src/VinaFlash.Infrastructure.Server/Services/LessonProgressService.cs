using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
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

    public LessonProgressService(
        AppDbContext db,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock)
    {
        _db = db;
        _xpCalculator = xpCalculator;
        _clock = clock;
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
                CurrentStreak: stats.CurrentStreak,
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

        // 4. Đọc trần XP mỗi bài mỗi ngày từ AppSettings (mặc định 40)
        int dailyLessonCap = await GetIntSettingAsync("dailyXpCapPerLesson", XpStreakCalculator.DefaultDailyLessonXpCap, ct);

        var startOfLocalDayUtc = now.Date.AddHours(-14); // Biên an toàn để lọc trong ngày
        var recentLessonAttempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == userId && a.LessonId == lesson.Id && a.CompletedAt >= startOfLocalDayUtc)
            .Select(a => new { a.CompletedAt, a.XpAwarded })
            .ToListAsync(ct);

        int xpAlreadyEarnedForLessonToday = recentLessonAttempts
            .Where(a => _xpCalculator.ResolveLocalDate(a.CompletedAt, stats.TimeZoneId) == todayLocal)
            .Sum(a => a.XpAwarded);

        // 5. Server tự tính XP (client không thể tự khai báo XP)
        var xpCalc = _xpCalculator.CalculateLessonXp(
            lesson.XpReward,
            request.TotalQuestions,
            request.CorrectCount,
            xpAlreadyEarnedForLessonToday,
            dailyLessonCap);

        var completedAtUtc = request.CompletedAtUtc?.ToUniversalTime() ?? now;
        if (completedAtUtc > now.AddMinutes(5))
        {
            completedAtUtc = now;
        }

        var attempt = new LessonAttempt
        {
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

        // 6. Cập nhật UserProfileStats & DailyActivity
        var activity = await _db.DailyActivities
            .FirstOrDefaultAsync(d => d.UserId == userId && d.ActivityDateLocal == todayLocal, ct);

        if (activity is null)
        {
            activity = new DailyActivity
            {
                UserId = userId,
                ActivityDateLocal = todayLocal,
                XpEarned = 0,
                LessonsCompleted = 0,
                CardsReviewed = 0,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.DailyActivities.Add(activity);
        }

        if (xpCalc.IsPassed)
        {
            activity.LessonsCompleted += 1;
        }

        if (xpCalc.XpAwarded > 0)
        {
            activity.XpEarned += xpCalc.XpAwarded;
            stats.TotalXp += xpCalc.XpAwarded;

            var streakUpdate = _xpCalculator.UpdateStreak(
                stats.LastStudyDateLocal,
                todayLocal,
                stats.CurrentStreak,
                stats.LongestStreak);

            stats.CurrentStreak = streakUpdate.CurrentStreak;
            stats.LongestStreak = streakUpdate.LongestStreak;
            stats.LastStudyDateLocal = streakUpdate.LastStudyDateLocal;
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

        // 7. Đánh giá và mở khóa thành tích mới
        var newlyUnlocked = await EvaluateAndUnlockAchievementsAsync(userId, stats, now, ct);

        return Result<LessonAttemptResultDto>.Success(new LessonAttemptResultDto(
            AttemptId: attempt.Id,
            LessonId: attempt.LessonId,
            IsDuplicate: false,
            IsPassed: attempt.IsPassed,
            AccuracyPercent: xpCalc.AccuracyPercent,
            XpAwarded: attempt.XpAwarded,
            HitDailyLessonCap: xpCalc.HitDailyLessonCap,
            TotalXp: stats.TotalXp,
            TodayXp: activity.XpEarned,
            DailyGoalXp: stats.DailyGoalXp,
            CurrentStreak: stats.CurrentStreak,
            LongestStreak: stats.LongestStreak,
            NewlyUnlockedAchievements: newlyUnlocked));
    }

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

    public async Task<bool> IsHeartsEnabledAsync(CancellationToken ct = default)
    {
        var raw = await _db.AppSettings
            .AsNoTracking()
            .Where(s => s.Key == "heartsEnabled")
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);

        return string.Equals(raw?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
    }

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
}
