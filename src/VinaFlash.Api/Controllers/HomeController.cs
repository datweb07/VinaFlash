using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/home")]
public sealed class HomeController(
    AppDbContext db,
    ILessonProgressService progress,
    IStreakService streaks,
    IEconomyService economy,
    IAchievementAndQuestService quests,
    ISeasonalEventService events,
    IAiTutorService tutor,
    IXpStreakCalculator calculator,
    IDateTimeProvider clock) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType(typeof(HomeDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var userId = User.GetUserId();
        var now = clock.UtcNow;
        var stats = await progress.GetOrCreateStatsAsync(userId, ct);
        var today = calculator.ResolveLocalDate(now, stats.TimeZoneId);

        var todayXp = await db.DailyActivities.AsNoTracking()
            .Where(d => d.UserId == userId && d.ActivityDateLocal == today)
            .Select(d => d.XpEarned)
            .FirstOrDefaultAsync(ct);
        var wallet = await economy.GetWalletAsync(userId, ct);
        var questList = await quests.GetQuestsAsync(userId, ct);
        var activeEvents = await events.GetActiveEventsAsync(userId, ct);
        var quota = await tutor.GetQuotaAsync(userId, ct);

        var friendRequests = await db.Friendships.CountAsync(f =>
            (f.UserAId == userId || f.UserBId == userId) &&
            f.RequesterId != userId && f.Status == FriendshipStatus.Pending, ct);
        var gifts = await db.FriendGifts.CountAsync(g =>
            g.ReceiverUserId == userId && g.Status == GiftStatus.Pending && g.ExpiresAtUtc > now, ct);
        var unread = await db.NotificationLogs.CountAsync(n => n.UserId == userId && n.ReadAtUtc == null, ct);

        var chests = await db.WalletTransactions.AsNoTracking()
            .Where(t => t.UserId == userId && t.Reason == WalletTransactionReason.UnitChest && t.ReferenceId != null)
            .Select(t => t.ReferenceId!)
            .Distinct()
            .ToListAsync(ct);

        return Ok(new HomeDto(
            Streak: await streaks.GetEffectiveAsync(stats, ct),
            StudiedToday: stats.LastStudyDateLocal >= today,
            Coins: wallet.Coins,
            Gems: wallet.Gems,
            StreakFreezes: wallet.StreakFreezeCount,
            TodayXp: todayXp,
            DailyGoalXp: stats.DailyGoalXp,
            QuestsCompleted: questList.Count(q => q.IsCompleted),
            QuestsTotal: questList.Count,
            ActiveEvents: activeEvents.ActiveEvents,
            FriendRequests: friendRequests,
            PendingGifts: gifts,
            UnreadNotifications: unread,
            AiTutorEnabled: quota.IsFeatureEnabled && !quota.IsEmergencyDisabled,
            HeartsEnabled: await progress.IsHeartsEnabledAsync(ct),
            GeneratedAtUtc: now,
            OpenedChestUnitIds: chests.Select(Guid.Parse).ToList()));
    }
}
