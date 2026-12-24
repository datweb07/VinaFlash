using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class LeaderboardController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;

    public LeaderboardController(AppDbContext db, IXpStreakCalculator xpCalculator, IDateTimeProvider clock,
        IStreakService streakService)
    {
        _db = db;
        _xpCalculator = xpCalculator;
        _clock = clock;
        _streakService = streakService;
    }

    [HttpGet("weekly")]
    [ProducesResponseType(typeof(WeeklyLeaderboardDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetWeekly(CancellationToken ct)
    {
        var currentUserId = User.GetUserId();
        var todayVn = _xpCalculator.ResolveLocalDate(_clock.UtcNow, "Asia/Ho_Chi_Minh");

        // Tính Thứ 2 của tuần hiện tại theo múi giờ Việt Nam (UTC+7)
        int daysFromMonday = ((int)todayVn.DayOfWeek + 6) % 7;
        var weekStart = todayVn.AddDays(-daysFromMonday);
        var weekEnd = weekStart.AddDays(6);

        var weeklyScores = await _db.DailyActivities
            .AsNoTracking()
            .Where(d => d.ActivityDateLocal >= weekStart && d.ActivityDateLocal <= weekEnd && d.XpEarned > 0)
            .GroupBy(d => d.UserId)
            .Select(g => new { UserId = g.Key, WeeklyXp = g.Sum(x => x.XpEarned) })
            .OrderByDescending(x => x.WeeklyXp)
            .ToListAsync(ct);

        var top20Ids = weeklyScores.Take(20).Select(x => x.UserId).ToHashSet();
        top20Ids.Add(currentUserId);

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => top20Ids.Contains(u.Id))
            .Select(u => new { u.Id, u.DisplayName })
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var streaks = await _streakService.GetEffectiveManyAsync(
            await _db.UserProfileStats.AsNoTracking().Where(s => top20Ids.Contains(s.UserId)).ToListAsync(ct),
            ct);

        var topEntries = weeklyScores
            .Take(20)
            .Select((item, idx) => new LeaderboardEntryDto(
                Rank: idx + 1,
                UserId: item.UserId,
                DisplayName: users.GetValueOrDefault(item.UserId, "Người học"),
                WeeklyXp: item.WeeklyXp,
                CurrentStreak: streaks.GetValueOrDefault(item.UserId, 0),
                IsCurrentUser: item.UserId == currentUserId))
            .ToList();

        LeaderboardEntryDto? currentEntry = topEntries.FirstOrDefault(e => e.IsCurrentUser);
        if (currentEntry is null)
        {
            int idx = weeklyScores.FindIndex(x => x.UserId == currentUserId);
            int weeklyXp = idx >= 0 ? weeklyScores[idx].WeeklyXp : 0;
            int rank = idx >= 0 ? idx + 1 : weeklyScores.Count + 1;
            currentEntry = new LeaderboardEntryDto(
                Rank: rank,
                UserId: currentUserId,
                DisplayName: users.GetValueOrDefault(currentUserId, "Bạn"),
                WeeklyXp: weeklyXp,
                CurrentStreak: streaks.GetValueOrDefault(currentUserId, 0),
                IsCurrentUser: true);
        }

        return Ok(new WeeklyLeaderboardDto(weekStart, weekEnd, topEntries, currentEntry));
    }
}
