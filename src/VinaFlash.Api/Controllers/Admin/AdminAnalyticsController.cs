using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/analytics")]
public sealed class AdminAnalyticsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IXpStreakCalculator _xpCalculator;

    public AdminAnalyticsController(AppDbContext db, IDateTimeProvider clock, IXpStreakCalculator xpCalculator)
    {
        _db = db;
        _clock = clock;
        _xpCalculator = xpCalculator;
    }

    /// <summary>Tính năng từ 1.5.0: bao nhiêu người mở, làm xong, quay lại trong 7 ngày. Chỉ đếm người đã đăng nhập.</summary>
    [HttpGet("features")]
    [ProducesResponseType(typeof(IReadOnlyList<FeatureUseRow>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetFeatureUse([FromServices] ILearnerSyncService learner, [FromQuery] int days = 14, CancellationToken ct = default) =>
        Ok(await learner.UsageAsync(days, ct));

    [HttpGet("overview")]
    [ProducesResponseType(typeof(AnalyticsOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetOverview(
        [FromQuery] DateOnly? from,
        [FromQuery] DateOnly? to,
        CancellationToken ct = default)
    {
        var todayVn = _xpCalculator.ResolveLocalDate(_clock.UtcNow, "Asia/Ho_Chi_Minh");
        var toDate = to ?? todayVn;
        var fromDate = from ?? toDate.AddDays(-13);
        if (fromDate > toDate) (fromDate, toDate) = (toDate, fromDate);
        if (toDate.DayNumber - fromDate.DayNumber > 90)
        {
            fromDate = toDate.AddDays(-90);
        }

        int totalUsers = await _db.Users.AsNoTracking().CountAsync(ct);

        var fromUtc = fromDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var toUtc = toDate.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);

        var usersCreatedInRange = await _db.Users
            .AsNoTracking()
            .Where(u => u.CreatedAt >= fromUtc && u.CreatedAt < toUtc)
            .Select(u => u.CreatedAt)
            .ToListAsync(ct);

        var newUsersByDate = usersCreatedInRange
            .GroupBy(dt => _xpCalculator.ResolveLocalDate(dt, "Asia/Ho_Chi_Minh"))
            .ToDictionary(g => g.Key, g => g.Count());

        var activitiesInRange = await _db.DailyActivities
            .AsNoTracking()
            .Where(d => d.ActivityDateLocal >= fromDate && d.ActivityDateLocal <= toDate)
            .ToListAsync(ct);

        var activityByDate = activitiesInRange
            .GroupBy(a => a.ActivityDateLocal)
            .ToDictionary(
                g => g.Key,
                g => (
                    ActiveUsers: g.Select(x => x.UserId).Distinct().Count(),
                    Lessons: g.Sum(x => x.LessonsCompleted),
                    Xp: g.Sum(x => x.XpEarned)
                ));

        var dailySeries = new List<DailyMetricPointDto>();
        for (var d = fromDate; d <= toDate; d = d.AddDays(1))
        {
            activityByDate.TryGetValue(d, out var act);
            dailySeries.Add(new DailyMetricPointDto(
                Date: d,
                ActiveUsers: act.ActiveUsers,
                NewUsers: newUsersByDate.GetValueOrDefault(d, 0),
                LessonsCompleted: act.Lessons,
                XpEarned: act.Xp));
        }

        // DAU / WAU / MAU tính từ DailyActivities
        var dau = await _db.DailyActivities.AsNoTracking()
            .Where(d => d.ActivityDateLocal == todayVn)
            .Select(d => d.UserId).Distinct().CountAsync(ct);

        var wau = await _db.DailyActivities.AsNoTracking()
            .Where(d => d.ActivityDateLocal >= todayVn.AddDays(-6) && d.ActivityDateLocal <= todayVn)
            .Select(d => d.UserId).Distinct().CountAsync(ct);

        var mau = await _db.DailyActivities.AsNoTracking()
            .Where(d => d.ActivityDateLocal >= todayVn.AddDays(-29) && d.ActivityDateLocal <= todayVn)
            .Select(d => d.UserId).Distinct().CountAsync(ct);

        // Weekly Cohort Retention (4 tuần gần nhất: đăng ký ở tuần W, quay lại học ở tuần W+1)
        int daysFromMonday = ((int)todayVn.DayOfWeek + 6) % 7;
        var currentWeekMonday = todayVn.AddDays(-daysFromMonday);
        var earliestCohortMonday = currentWeekMonday.AddDays(-28);

        var cohortUsers = await _db.Users
            .AsNoTracking()
            .Where(u => u.CreatedAt >= earliestCohortMonday.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7))
            .Select(u => new { u.Id, u.CreatedAt })
            .ToListAsync(ct);

        var recentActivityPairs = await _db.DailyActivities
            .AsNoTracking()
            .Where(d => d.ActivityDateLocal >= earliestCohortMonday)
            .Select(d => new { d.UserId, d.ActivityDateLocal })
            .ToListAsync(ct);

        var activityLookup = recentActivityPairs
            .GroupBy(x => x.UserId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.ActivityDateLocal).ToHashSet());

        var weeklyRetention = new List<WeeklyRetentionPointDto>();
        for (int w = 4; w >= 1; w--)
        {
            var weekStart = currentWeekMonday.AddDays(-7 * w);
            var weekEnd = weekStart.AddDays(6);
            var nextWeekStart = weekStart.AddDays(7);
            var nextWeekEnd = nextWeekStart.AddDays(6);

            var cohortIds = cohortUsers
                .Where(u =>
                {
                    var localCreated = _xpCalculator.ResolveLocalDate(u.CreatedAt, "Asia/Ho_Chi_Minh");
                    return localCreated >= weekStart && localCreated <= weekEnd;
                })
                .Select(u => u.Id)
                .ToList();

            int retained = cohortIds.Count(uid =>
                activityLookup.TryGetValue(uid, out var dates) &&
                dates.Any(dt => dt >= nextWeekStart && dt <= nextWeekEnd));

            double pct = cohortIds.Count > 0 ? Math.Round(100.0 * retained / cohortIds.Count, 1) : 0;
            weeklyRetention.Add(new WeeklyRetentionPointDto(weekStart, cohortIds.Count, retained, pct));
        }

        return Ok(new AnalyticsOverviewDto(
            FromDate: fromDate,
            ToDate: toDate,
            TotalUsers: totalUsers,
            NewUsersInRange: usersCreatedInRange.Count,
            Dau: dau,
            Wau: wau,
            Mau: mau,
            TotalLessonsCompletedInRange: activitiesInRange.Sum(a => a.LessonsCompleted),
            TotalXpInRange: activitiesInRange.Sum(a => a.XpEarned),
            DailySeries: dailySeries,
            WeeklyRetention: weeklyRetention));
    }

    [HttpGet("hard-lessons")]
    [ProducesResponseType(typeof(IReadOnlyList<HardLessonStatDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetHardLessons(CancellationToken ct = default)
    {
        var attempts = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.TotalQuestions > 0)
            .Select(a => new
            {
                a.LessonId,
                LessonTitle = a.Lesson != null ? a.Lesson.Title : "Bài học",
                UnitTitle = a.Lesson != null && a.Lesson.Unit != null ? a.Lesson.Unit.Title : "Chương",
                a.CorrectCount,
                a.TotalQuestions,
                a.IsPassed
            })
            .ToListAsync(ct);

        var stats = attempts
            .GroupBy(a => new { a.LessonId, a.LessonTitle, a.UnitTitle })
            .Select(g =>
            {
                int count = g.Count();
                double avgAcc = Math.Round(g.Average(x => 100.0 * x.CorrectCount / x.TotalQuestions), 1);
                double failRate = Math.Round(100.0 * g.Count(x => !x.IsPassed) / count, 1);
                return new HardLessonStatDto(g.Key.LessonId, g.Key.LessonTitle, g.Key.UnitTitle, count, avgAcc, failRate);
            })
            .OrderBy(x => x.AverageAccuracyPercent)
            .ThenByDescending(x => x.TotalAttempts)
            .Take(15)
            .ToList();

        return Ok(stats);
    }
}
