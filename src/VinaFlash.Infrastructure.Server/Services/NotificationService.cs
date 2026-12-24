using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class NotificationService : INotificationService
{
    private readonly AppDbContext _db;
    private readonly IPushNotificationSender _pushSender;
    private readonly IXpStreakCalculator _xpCalculator;
    private readonly IDateTimeProvider _clock;

    public NotificationService(
        AppDbContext db,
        IPushNotificationSender pushSender,
        IXpStreakCalculator xpCalculator,
        IDateTimeProvider clock)
    {
        _db = db;
        _pushSender = pushSender;
        _xpCalculator = xpCalculator;
        _clock = clock;
    }

    public async Task<NotificationPreferenceDto> GetPreferencesAsync(Guid userId, CancellationToken ct = default)
    {
        var pref = await GetOrCreatePreferenceAsync(userId, _clock.UtcNow, ct);
        return ToDto(pref);
    }

    public async Task<NotificationPreferenceDto> UpdatePreferencesAsync(
        Guid userId,
        NotificationPreferenceDto request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var pref = await GetOrCreatePreferenceAsync(userId, now, ct);

        pref.DailyReminderEnabled = request.DailyReminderEnabled;
        pref.DailyReminderTimeLocal = NotificationPolicyEngine.TryParseTime(request.DailyReminderTimeLocal, out _)
            ? request.DailyReminderTimeLocal.Trim()
            : "20:00";
        pref.StreakAtRiskEnabled = request.StreakAtRiskEnabled;
        pref.FriendSocialEnabled = request.FriendSocialEnabled;
        pref.SeasonalEventsEnabled = request.SeasonalEventsEnabled;
        pref.LeagueResultsEnabled = request.LeagueResultsEnabled;
        pref.QuietHoursEnabled = request.QuietHoursEnabled;
        pref.QuietHoursStartLocal = NotificationPolicyEngine.TryParseTime(request.QuietHoursStartLocal, out _)
            ? request.QuietHoursStartLocal.Trim()
            : "22:00";
        pref.QuietHoursEndLocal = NotificationPolicyEngine.TryParseTime(request.QuietHoursEndLocal, out _)
            ? request.QuietHoursEndLocal.Trim()
            : "07:00";
        pref.MaxNotificationsPerDay = Math.Clamp(request.MaxNotificationsPerDay, 1, NotificationPolicyEngine.MaxAllowedDailyCap);
        pref.TimeZoneId = string.IsNullOrWhiteSpace(request.TimeZoneId) ? "Asia/Ho_Chi_Minh" : request.TimeZoneId.Trim();
        pref.MarkUpdated(now);

        await _db.SaveChangesAsync(ct);
        return ToDto(pref);
    }

    public async Task<Result<bool>> RegisterDeviceTokenAsync(
        Guid userId,
        RegisterDeviceTokenRequest request,
        CancellationToken ct = default)
    {
        string token = request.Token?.Trim() ?? string.Empty;
        if (token.Length < 10)
        {
            return Result<bool>.Failure("INVALID_TOKEN", "Token thiết bị không hợp lệ.");
        }

        var now = _clock.UtcNow;
        var existing = await _db.UserDeviceTokens
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(t => t.Token == token, ct);

        if (existing is not null)
        {
            existing.IsDeleted = false;
            existing.UserId = userId;
            existing.Platform = request.Platform;
            existing.DeviceName = string.IsNullOrWhiteSpace(request.DeviceName) ? existing.DeviceName : request.DeviceName.Trim();
            existing.IsActive = true;
            existing.LastRegisteredAtUtc = now;
            existing.MarkUpdated(now);
        }
        else
        {
            _db.UserDeviceTokens.Add(new UserDeviceToken
            {
                UserId = userId,
                Token = token,
                Platform = request.Platform,
                DeviceName = string.IsNullOrWhiteSpace(request.DeviceName) ? null : request.DeviceName.Trim(),
                IsActive = true,
                LastRegisteredAtUtc = now,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> UnregisterDeviceTokenAsync(Guid userId, string token, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(token)) return Result<bool>.Success(true);

        var row = await _db.UserDeviceTokens
            .FirstOrDefaultAsync(t => t.UserId == userId && t.Token == token.Trim(), ct);

        if (row is not null)
        {
            row.IsActive = false;
            row.MarkUpdated(_clock.UtcNow);
            await _db.SaveChangesAsync(ct);
        }

        return Result<bool>.Success(true);
    }

    public async Task<int> DeactivateAllUserTokensAsync(Guid userId, CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var rows = await _db.UserDeviceTokens
            .Where(t => t.UserId == userId && t.IsActive)
            .ToListAsync(ct);

        foreach (var r in rows)
        {
            r.IsActive = false;
            r.MarkUpdated(now);
        }

        if (rows.Count > 0) await _db.SaveChangesAsync(ct);
        return rows.Count;
    }

    public async Task<NotificationDispatchResultDto> DispatchAsync(
        NotificationDispatchRequest request,
        CancellationToken ct = default)
    {
        var now = _clock.UtcNow;
        var pref = await GetOrCreatePreferenceAsync(request.TargetUserId, now, ct);
        var prefDto = ToDto(pref);

        var localDate = _xpCalculator.ResolveLocalDate(now, pref.TimeZoneId);
        var localTime = ResolveLocalTime(now, pref.TimeZoneId);

        bool hasStudiedToday = await _db.DailyActivities.AsNoTracking()
            .AnyAsync(d => d.UserId == request.TargetUserId &&
                           d.ActivityDateLocal == localDate &&
                           (d.XpEarned > 0 || d.LessonsCompleted > 0 || d.CardsReviewed > 0), ct);

        int sentToday = await _db.NotificationLogs.AsNoTracking()
            .CountAsync(l => l.UserId == request.TargetUserId && l.SentDateLocal == localDate, ct);

        var eval = NotificationPolicyEngine.EvaluateDispatch(prefDto, request.Category, localTime, hasStudiedToday, sentToday);
        var (title, body) = NotificationPolicyEngine.BuildGentleCopy(request.Category, request.CustomSubjectName);

        if (!eval.Allowed)
        {
            return new NotificationDispatchResultDto(false, false, eval.SuppressedReason, title, body);
        }

        var activeTokens = await _db.UserDeviceTokens.AsNoTracking()
            .Where(t => t.UserId == request.TargetUserId && t.IsActive)
            .Select(t => t.Token)
            .ToListAsync(ct);

        bool anyPushDelivered = false;
        foreach (var token in activeTokens)
        {
            if (await _pushSender.SendAsync(token, title, body, request.Category, ct))
            {
                anyPushDelivered = true;
            }
        }

        _db.NotificationLogs.Add(new NotificationLog
        {
            UserId = request.TargetUserId,
            Category = request.Category,
            Title = title,
            Body = body,
            WasDeliveredPush = anyPushDelivered,
            SentDateLocal = localDate,
            SentAtUtc = now,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _db.SaveChangesAsync(ct);

        return new NotificationDispatchResultDto(true, anyPushDelivered, null, title, body);
    }

    public async Task<IReadOnlyList<NotificationHistoryItemDto>> GetHistoryAsync(
        Guid userId,
        int limit = 30,
        CancellationToken ct = default)
    {
        int safe = Math.Clamp(limit, 1, 100);
        // Mở hộp thư là đã đọc
        var unread = await _db.NotificationLogs.Where(l => l.UserId == userId && l.ReadAtUtc == null).ToListAsync(ct);
        if (unread.Count > 0)
        {
            foreach (var log in unread) log.ReadAtUtc = _clock.UtcNow;
            await _db.SaveChangesAsync(ct);
        }

        return await _db.NotificationLogs.AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.SentAtUtc)
            .Take(safe)
            .Select(l => new NotificationHistoryItemDto(
                l.Id, l.Category, l.Title, l.Body, l.WasDeliveredPush, l.SentAtUtc))
            .ToListAsync(ct);
    }

    private async Task<NotificationPreference> GetOrCreatePreferenceAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var pref = await _db.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
        if (pref is not null) return pref;

        pref = new NotificationPreference
        {
            UserId = userId,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.NotificationPreferences.Add(pref);
        await _db.SaveChangesAsync(ct);
        return pref;
    }

    private static TimeOnly ResolveLocalTime(DateTime utcNow, string timeZoneId)
    {
        try
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(timeZoneId);
            return TimeOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(utcNow, tz));
        }
        catch
        {
            return TimeOnly.FromDateTime(utcNow.AddHours(7));
        }
    }

    private static NotificationPreferenceDto ToDto(NotificationPreference p) => new(
        p.DailyReminderEnabled,
        p.DailyReminderTimeLocal,
        p.StreakAtRiskEnabled,
        p.FriendSocialEnabled,
        p.SeasonalEventsEnabled,
        p.LeagueResultsEnabled,
        p.QuietHoursEnabled,
        p.QuietHoursStartLocal,
        p.QuietHoursEndLocal,
        p.MaxNotificationsPerDay,
        p.TimeZoneId);
}
