using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Notifications;

public sealed record NotificationPreferenceDto(
    bool DailyReminderEnabled,
    string DailyReminderTimeLocal,
    bool StreakAtRiskEnabled,
    bool FriendSocialEnabled,
    bool SeasonalEventsEnabled,
    bool LeagueResultsEnabled,
    bool QuietHoursEnabled,
    string QuietHoursStartLocal,
    string QuietHoursEndLocal,
    int MaxNotificationsPerDay,
    string TimeZoneId);

public sealed record RegisterDeviceTokenRequest(
    string Token,
    DevicePlatform Platform,
    string? DeviceName = null);

public sealed record UnregisterDeviceTokenRequest(string Token);

public sealed record NotificationDispatchRequest(
    Guid TargetUserId,
    NotificationCategory Category,
    string? CustomSubjectName = null,
    string? Title = null,
    string? Body = null,
    string? DedupeKey = null,
    bool InboxOnly = false);

public sealed record NotificationDispatchResultDto(
    bool Allowed,
    bool PushSent,
    string? SuppressedReason,
    string Title,
    string Body);

public sealed record NotificationHistoryItemDto(
    Guid Id,
    NotificationCategory Category,
    string Title,
    string Body,
    bool WasDeliveredPush,
    DateTime SentAtUtc,
    bool IsRead = false);

/// <summary>
/// Cổng trừu tượng gửi Push Notification (FCM HTTP v1 / NoOp khi tắt feature flag) để không phụ thuộc cứng vào SDK ngoài.
/// </summary>
public interface IPushNotificationSender
{
    Task<bool> SendAsync(string deviceToken, string title, string body, NotificationCategory category, CancellationToken ct = default);
}

public interface INotificationService
{
    Task<NotificationPreferenceDto> GetPreferencesAsync(Guid userId, CancellationToken ct = default);
    Task<NotificationPreferenceDto> UpdatePreferencesAsync(Guid userId, NotificationPreferenceDto request, CancellationToken ct = default);
    Task<Result<bool>> RegisterDeviceTokenAsync(Guid userId, RegisterDeviceTokenRequest request, CancellationToken ct = default);
    Task<Result<bool>> UnregisterDeviceTokenAsync(Guid userId, string token, CancellationToken ct = default);
    Task<int> DeactivateAllUserTokensAsync(Guid userId, CancellationToken ct = default);
    Task<NotificationDispatchResultDto> DispatchAsync(NotificationDispatchRequest request, CancellationToken ct = default);
    Task<IReadOnlyList<NotificationHistoryItemDto>> GetHistoryAsync(Guid userId, int limit = 30, CancellationToken ct = default);
    Task MarkAllReadAsync(Guid userId, CancellationToken ct = default);
}
