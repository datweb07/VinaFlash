using VinaFlash.Application.Events;

namespace VinaFlash.Mobile.Services;

/// <summary>
/// Nhắc trên máy khi sự kiện còn khoảng 24 giờ. Chỉ Android; không cần máy chủ đẩy thông báo.
/// Chưa cấp quyền thông báo thì hệ điều hành tự bỏ qua, ta không xin thêm.
/// </summary>
public static class EventReminders
{
    private const string OffKey = "event_reminder_off";
    private const string ScheduledKey = "event_reminder_ids";

    /// <summary>Đặt, dời hoặc hủy lời nhắc cho khớp danh sách sự kiện mới nhất.</summary>
    public static void Sync(IEnumerable<SeasonalEventSummaryDto> events)
    {
        var scheduled = new List<Guid>();
        if (!Preferences.Default.Get(OffKey, false))
        {
            foreach (var item in events.Where(e => !e.IsEmergencyDisabled))
            {
                var ends = new DateTimeOffset(DateTime.SpecifyKind(item.EndsAtUtc, DateTimeKind.Utc)).ToLocalTime();
                var at = SeasonalEventPolicy.ReminderTime(ends);
                if (at <= DateTimeOffset.Now) continue;

                // Hết "hết ngày 03/01" là 00:00 ngày 04; hiển thị 23:59 ngày 03 cho khỏi nhầm
                Schedule(item.EventId, at, $"{item.Name} sắp kết thúc",
                    $"Sự kiện kết thúc lúc {ends.AddMinutes(-1):HH:mm dd/MM}. Vào học để gom nốt {item.CurrencyName} nhé!");
                scheduled.Add(item.EventId);
            }
        }

        foreach (var id in Saved().Except(scheduled)) Cancel(id);
        Preferences.Default.Set(ScheduledKey, string.Join(',', scheduled));
    }

    /// <summary>Theo công tắc "Sự kiện theo mùa" trong Cài đặt thông báo.</summary>
    public static void SetEnabled(bool enabled)
    {
        Preferences.Default.Set(OffKey, !enabled);
        if (!enabled) Sync([]);
    }

    private static IEnumerable<Guid> Saved() => Preferences.Default.Get(ScheduledKey, string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries)
        .Select(Guid.Parse);

    private static void Schedule(Guid eventId, DateTimeOffset at, string title, string body)
    {
#if ANDROID
        Platforms.Android.EventReminderReceiver.Schedule(eventId, at, title, body);
#endif
    }

    private static void Cancel(Guid eventId)
    {
#if ANDROID
        Platforms.Android.EventReminderReceiver.Cancel(eventId);
#endif
    }
}
