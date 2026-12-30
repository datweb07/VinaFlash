using VinaFlash.Application.Notifications;
using VinaFlash.Application.Plans;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Services;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Jobs;

public sealed record JobResult(int Processed, int Failed, string Summary);

/// <summary>Một việc định kỳ. Phải chạy lại nhiều lần được mà không gây hại, vì lịch bên ngoài có thể gọi lặp.</summary>
public interface IScheduledJob
{
    string Name { get; }
    Task<JobResult> RunAsync(CancellationToken ct);
}

/// <summary>Chốt mọi tuần giải đấu đã kết thúc. Tuần đã chốt rồi thì bỏ qua.</summary>
public sealed class LeagueSettleJob : IScheduledJob
{
    private readonly ILeagueService _league;

    public LeagueSettleJob(ILeagueService league) => _league = league;

    public string Name => "league-settle";

    public async Task<JobResult> RunAsync(CancellationToken ct)
    {
        var settled = await _league.SettleAllEndedSeasonsAsync(ct);
        return new JobResult(settled.Count, 0, settled.Count == 0
            ? "Không có tuần nào cần chốt."
            : $"Đã chốt tuần {string.Join(", ", settled.Select(s => s.WeekKey))}.");
    }
}

/// <summary>Chốt tuần còn sót, xóa tài khoản đến hạn và dọn nhật ký cũ. Không bao giờ đụng tới sổ cái ví.</summary>
public sealed class DailyMaintenanceJob : IScheduledJob
{
    public const int NotificationLogDays = 60;
    public const int FeedEventDays = 90;
    public const int JobRunDays = 30;
    public const int AiCallDays = 7;
    public const int AiDayDays = 60;

    private readonly AppDbContext _db;
    private readonly ILeagueService _league;
    private readonly IComplianceService _compliance;
    private readonly IDateTimeProvider _clock;

    public DailyMaintenanceJob(AppDbContext db, ILeagueService league, IComplianceService compliance, IDateTimeProvider clock)
    {
        _db = db;
        _league = league;
        _compliance = compliance;
        _clock = clock;
    }

    public string Name => "daily-maintenance";

    public async Task<JobResult> RunAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        var notes = new List<string>();
        int processed = 0;
        int failed = 0;

        // Từng phần độc lập: một phần hỏng không được cản việc xóa tài khoản đã hứa với người dùng.
        await StepAsync("chốt giải đấu", async () =>
        {
            var settled = await _league.SettleAllEndedSeasonsAsync(ct);
            processed += settled.Count;
            return $"chốt {settled.Count} tuần";
        });

        await StepAsync("xóa tài khoản", async () =>
        {
            var result = await _compliance.AnonymizeDueAccountsAsync(ct);
            processed += result.Succeeded;
            failed += result.Failed;
            return $"xóa {result.Succeeded} tài khoản, lỗi {result.Failed}";
        });

        await StepAsync("dọn dữ liệu cũ", async () =>
        {
            var notificationCutoff = now.AddDays(-NotificationLogDays);
            var feedCutoff = now.AddDays(-FeedEventDays);
            var jobCutoff = now.AddDays(-JobRunDays);
            int notifications = await _db.NotificationLogs.IgnoreQueryFilters()
                .Where(n => n.SentAtUtc < notificationCutoff).ExecuteDeleteAsync(ct);
            int events = await _db.ActivityEvents.IgnoreQueryFilters()
                .Where(e => e.CreatedAt < feedCutoff).ExecuteDeleteAsync(ct);
            int jobs = await _db.JobRuns
                .Where(j => j.StartedAtUtc < jobCutoff && j.Status != JobRunStatus.Running).ExecuteDeleteAsync(ct);
            var codeCutoff = now.AddDays(-1);
            await _db.PasswordResetCodes.IgnoreQueryFilters()
                .Where(c => c.ExpiresAtUtc < codeCutoff).ExecuteDeleteAsync(ct);
            var callCutoff = now.AddDays(-AiCallDays);
            var dayCutoff = DateOnly.FromDateTime(now.AddDays(-AiDayDays));
            await _db.AiModelCalls.Where(c => c.AtUtc < callCutoff).ExecuteDeleteAsync(ct);
            await _db.AiModelDays.Where(d => d.Day < dayCutoff).ExecuteDeleteAsync(ct);
            processed += notifications + events + jobs;
            return $"dọn {notifications} thông báo, {events} tin bảng tin, {jobs} nhật ký việc";
        });

        return new JobResult(processed, failed, string.Join("; ", notes) + ".");

        async Task StepAsync(string name, Func<Task<string>> step)
        {
            try
            {
                notes.Add(await step());
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                _db.ChangeTracker.Clear();
                failed++;
                notes.Add($"LỖI {name}: {ex.GetBaseException().Message}");
            }
        }
    }
}

/// <summary>
/// Gửi chiến dịch đến giờ; khi công tắc FCM bật thì đẩy tin "sự kiện bắt đầu" cho người có thiết bị.
/// Nhắc học và giữ chuỗi do điện thoại tự hẹn nên máy chủ không gửi, tránh báo hai lần.
/// </summary>
public sealed class RemindersJob : IScheduledJob
{
    private readonly AppDbContext _db;
    private readonly ICampaignSender _campaigns;
    private readonly INotificationService _notifications;
    private readonly IDateTimeProvider _clock;
    private readonly IPlanService _plans;
    private readonly IFeatureService _features;

    public RemindersJob(AppDbContext db, ICampaignSender campaigns, INotificationService notifications, IDateTimeProvider clock, IPlanService plans, IFeatureService features)
    {
        _features = features;
        _plans = plans;
        _db = db;
        _campaigns = campaigns;
        _notifications = notifications;
        _clock = clock;
    }

    public string Name => "reminders";

    public async Task<JobResult> RunAsync(CancellationToken ct)
    {
        var now = _clock.UtcNow;
        int campaigns = await _campaigns.SendDueAsync(ct);
        int plans = await _plans.SendExpiryRemindersAsync(ct);

        int pushed = 0;
        if (await _features.IsOnAsync(FeatureCodes.Push, null, ct))
        {
            var events = await _db.SeasonalEvents.AsNoTracking()
                .Where(e => !e.IsEmergencyDisabled && e.Status != SeasonalEventStatus.Draft
                    && e.StartsAtUtc <= now && e.EndsAtUtc > now && e.StartsAtUtc > now.AddDays(-3))
                .Select(e => new { e.Id, e.Name })
                .ToListAsync(ct);
            var owners = events.Count == 0 ? [] : await _db.UserDeviceTokens.AsNoTracking()
                .Where(t => t.IsActive).Select(t => t.UserId).Distinct().ToListAsync(ct);

            foreach (var ev in events)
            {
                foreach (var userId in owners)
                {
                    var result = await _notifications.DispatchAsync(new NotificationDispatchRequest(
                        userId, NotificationCategory.SeasonalEvent, ev.Name, DedupeKey: $"event-start:{ev.Id:N}"), ct);
                    if (result.PushSent) pushed++;
                }
            }
        }

        return new JobResult(campaigns + pushed + plans, 0, $"Xử lý {campaigns} chiến dịch, đẩy {pushed} tin sự kiện, báo {plans} gói sắp hết hạn.");
    }
}
