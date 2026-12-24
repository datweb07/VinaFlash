using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public interface ICampaignSender
{
    /// <summary>Gửi tiếp tới khi xong hoặc hết thời gian cho phép. Gọi lại nhiều lần không gửi trùng.</summary>
    Task<NotificationCampaign?> SendAsync(Guid campaignId, CancellationToken ct = default);

    /// <summary>Chiến dịch đặt lịch đã đến giờ và chiến dịch đang gửi dở.</summary>
    Task<int> SendDueAsync(CancellationToken ct = default);
}

public sealed class CampaignSender : ICampaignSender
{
    public static readonly string[] Segments = ["All", "StreakAtRisk", "Active7Days", "Inactive3Days"];
    private const int BatchSize = 100;
    private static readonly TimeSpan Budget = TimeSpan.FromSeconds(20);

    private readonly AppDbContext _db;
    private readonly INotificationService _notifications;
    private readonly IStreakService _streaks;
    private readonly IXpStreakCalculator _xp;
    private readonly IDateTimeProvider _clock;

    public CampaignSender(AppDbContext db, INotificationService notifications, IStreakService streaks,
        IXpStreakCalculator xp, IDateTimeProvider clock)
    {
        _db = db;
        _notifications = notifications;
        _streaks = streaks;
        _xp = xp;
        _clock = clock;
    }

    public async Task<int> SendDueAsync(CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var due = await _db.NotificationCampaigns.AsNoTracking()
            .Where(c => c.Status == "Sending" || (c.Status == "Scheduled" && c.ScheduledAtUtc <= now))
            .Select(c => c.Id)
            .ToListAsync(ct);
        foreach (var id in due) await SendAsync(id, ct);
        return due.Count;
    }

    public async Task<NotificationCampaign?> SendAsync(Guid campaignId, CancellationToken ct = default)
    {
        var campaign = await _db.NotificationCampaigns.FirstOrDefaultAsync(c => c.Id == campaignId, ct);
        if (campaign is null || campaign.Status is "Sent" or "Cancelled") return campaign;

        campaign.Status = "Sending";
        campaign.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        string key = $"campaign:{campaign.Id:N}";
        var audience = await AudienceAsync(campaign.AudienceSegment, _clock.UtcNow, ct);
        var reached = await _db.NotificationLogs.IgnoreQueryFilters()
            .Where(l => l.DedupeKey == key).Select(l => l.UserId).ToListAsync(ct);
        var waiting = audience.Except(reached).ToList();

        var started = System.Diagnostics.Stopwatch.StartNew();
        int done = 0;
        foreach (var batch in waiting.Chunk(BatchSize))
        {
            foreach (var userId in batch)
            {
                try
                {
                    var result = await _notifications.DispatchAsync(new NotificationDispatchRequest(
                        userId, NotificationCategory.Announcement,
                        Title: campaign.Title, Body: campaign.Body, DedupeKey: key), ct);
                    if (result.SuppressedReason != "DUPLICATE")
                    {
                        campaign.TargetCount++;
                        if (result.PushSent) campaign.PushedCount++;
                        else if (!result.Allowed) campaign.BlockedCount++;
                    }
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    campaign.FailedCount++;
                    System.Diagnostics.Trace.TraceWarning("Chiến dịch {0}: {1}", campaign.Id, ex.GetBaseException().Message);
                }

                done++;
            }

            campaign.MarkUpdated(_clock.UtcNow);
            await _db.SaveChangesAsync(ct);
            if (started.Elapsed > Budget) break;
        }

        // Chỉ ghi "Đã gửi" khi đã xử lý hết; còn lại thì việc định kỳ hoặc lần bấm sau làm tiếp
        if (done >= waiting.Count)
        {
            campaign.Status = "Sent";
            campaign.SentAtUtc = _clock.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return campaign;
    }

    private async Task<List<Guid>> AudienceAsync(string segment, DateTime now, CancellationToken ct)
    {
        var everyone = _db.Users.AsNoTracking().Where(u => !u.IsLocked);
        switch (segment)
        {
            case "Active7Days":
                var week = DateOnly.FromDateTime(now.AddDays(-7));
                return await everyone.Where(u => _db.DailyActivities.Any(d => d.UserId == u.Id && d.ActivityDateLocal >= week))
                    .Select(u => u.Id).ToListAsync(ct);
            case "Inactive3Days":
                var recent = DateOnly.FromDateTime(now.AddDays(-3));
                return await everyone.Where(u => !_db.DailyActivities.Any(d => d.UserId == u.Id && d.ActivityDateLocal >= recent))
                    .Select(u => u.Id).ToListAsync(ct);
            case "StreakAtRisk":
                var oldest = DateOnly.FromDateTime(now).AddDays(-3);
                var candidates = await _db.UserProfileStats.AsNoTracking()
                    .Where(s => s.CurrentStreak > 0 && s.LastStudyDateLocal >= oldest)
                    .ToListAsync(ct);
                var effective = await _streaks.GetEffectiveManyAsync(candidates, ct);
                return candidates
                    .Where(s => effective[s.UserId] > 0 && s.LastStudyDateLocal < _xp.ResolveLocalDate(now, s.TimeZoneId))
                    .Select(s => s.UserId).ToList();
            default:
                return await everyone.Select(u => u.Id).ToListAsync(ct);
        }
    }
}
