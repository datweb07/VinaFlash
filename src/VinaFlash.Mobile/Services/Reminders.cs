using VinaFlash.Mobile.Resources.Strings;
using System.Globalization;
using System.Text.Json;
using VinaFlash.Application.Events;
using VinaFlash.Application.Notifications;

namespace VinaFlash.Mobile.Services;

public sealed record LocalAlarm(int Id, DateTimeOffset At, string Title, string Body, string Channel, string Route);

/// <summary>
/// Lời nhắc do chính máy hẹn (Android, iPhone, Mac): nhắc học, giữ chuỗi, sự kiện sắp hết. Trạng thái nằm trong Preferences
/// để sau khi khởi động lại máy có thể dựng lại toàn bộ mà không cần mở app.
/// </summary>
public static class Reminders
{
    public const int DailyId = 1001;
    public const int StreakId = 1002;

    private sealed record EventEnd(Guid Id, string Name, string Currency, DateTime EndsAtUtc);

    public static void SetDaily(bool enabled, string hhMm)
    {
        Preferences.Default.Set("rem_daily_on", enabled);
        Preferences.Default.Set("rem_daily_time", hhMm);
        Reschedule();
    }

    public static void SetStreakEnabled(bool enabled)
    {
        Preferences.Default.Set("rem_streak_on", enabled);
        Reschedule();
    }

    public static void SetEventsEnabled(bool enabled)
    {
        Preferences.Default.Set("rem_events_on", enabled);
        Reschedule();
    }

    /// <summary>Gọi khi vừa học xong hoặc khi máy chủ cho biết hôm nay đã học.</summary>
    public static void MarkStudied(int streak)
    {
        Preferences.Default.Set("rem_studied", DateOnly.FromDateTime(DateTime.Now).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture));
        Preferences.Default.Set("rem_streak", streak);
        Reschedule();
    }

    public static bool StudiedToday => LastStudy == DateOnly.FromDateTime(DateTime.Now);

    private static DateOnly? LastStudy => DateOnly.TryParseExact(Preferences.Default.Get("rem_studied", string.Empty),
        "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day) ? day : null;

    public static void SyncEvents(IEnumerable<SeasonalEventSummaryDto> events)
    {
        var ends = events.Where(e => !e.IsEmergencyDisabled)
            .Select(e => new EventEnd(e.EventId, e.Name, e.CurrencyName, DateTime.SpecifyKind(e.EndsAtUtc, DateTimeKind.Utc)))
            .ToList();
        Preferences.Default.Set("rem_events", JsonSerializer.Serialize(ends));
        Reschedule();
    }

    /// <summary>Chuyện thật sắp tới: nhắc một lần duy nhất, tối hôm trước.</summary>
    public static void SetMyEvents(IEnumerable<MyEventDay> events)
    {
        string json = JsonSerializer.Serialize(events);
        if (json == Preferences.Default.Get("rem_my_events", "[]")) return;
        Preferences.Default.Set("rem_my_events", json);
        Reschedule();
    }

    /// <summary>Hủy các hẹn cũ rồi hẹn lại theo trạng thái hiện tại.</summary>
    public static void Reschedule()
    {
#if ANDROID
        try
        {
            var alarms = Plan(DateTimeOffset.Now);
            var old = Preferences.Default.Get("rem_ids", string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse);
            foreach (int id in old.Except(alarms.Select(a => a.Id))) Platforms.Android.AndroidReminders.Cancel(id);
            foreach (var alarm in alarms) Platforms.Android.AndroidReminders.Schedule(alarm);
            Preferences.Default.Set("rem_ids", string.Join(',', alarms.Select(a => a.Id)));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
#elif VF_APPLE
        try
        {
            Platforms.Apple.AppleReminders.Replace(Plan(DateTimeOffset.Now).SelectMany(Ahead));
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
        }
#endif
    }

#if VF_APPLE
    // Máy Apple không cho app chạy lúc tới giờ để hẹn lần sau, nên hẹn sẵn hai tuần. Lâu hơn thế không mở app thì thôi nhắc
    private const int DaysAhead = 14;

    private static IEnumerable<LocalAlarm> Ahead(LocalAlarm alarm) => alarm.Id == DailyId
        ? ReminderSchedule.DailyAhead(DateTimeOffset.Now, TimeOnly.FromDateTime(alarm.At.LocalDateTime), StudiedToday, DaysAhead).Select(at => alarm with { At = at })
        : [alarm];
#endif

    private static List<LocalAlarm> Plan(DateTimeOffset now)
    {
        var alarms = new List<LocalAlarm>();

        if (Preferences.Default.Get("rem_daily_on", false) &&
            NotificationPolicyEngine.TryParseTime(Preferences.Default.Get("rem_daily_time", "20:00"), out var time))
        {
            alarms.Add(new LocalAlarm(DailyId, ReminderSchedule.NextDaily(now, time, StudiedToday),
                AppStrings.GioHocTiengAnhNheNhang, AppStrings.VaiPhutHomNayLaBan,
                ReminderSchedule.StudyChannel, "//learn"));
        }

        if (Preferences.Default.Get("rem_streak_on", true) &&
            ReminderSchedule.StreakReminder(now, LastStudy, Preferences.Default.Get("rem_streak", 0)) is { } streakAt)
        {
            alarms.Add(new LocalAlarm(StreakId, streakAt,
                string.Format(AppStrings.ChuoiNgayCuaBanFormat, Preferences.Default.Get("rem_streak", 0)), AppStrings.MotBaiNganToiNayLa,
                ReminderSchedule.StudyChannel, "//learn"));
        }

        if (Preferences.Default.Get("rem_events_on", true))
        {
            var events = JsonSerializer.Deserialize<List<EventEnd>>(Preferences.Default.Get("rem_events", "[]")) ?? [];
            foreach (var item in events)
            {
                var ends = new DateTimeOffset(DateTime.SpecifyKind(item.EndsAtUtc, DateTimeKind.Utc)).ToLocalTime();
                var at = SeasonalEventPolicy.ReminderTime(ends);
                if (at <= now) continue;

                // "Hết ngày 03/01" là 00:00 ngày 04; hiển thị 23:59 ngày 03 cho khỏi nhầm
                alarms.Add(new LocalAlarm(BitConverter.ToInt32(item.Id.ToByteArray(), 0), at, string.Format(AppStrings.SapKetThucFormat, item.Name),
                    string.Format(AppStrings.SuKienKetThucLucVaoFormat, ends.AddMinutes(-1), item.Currency),
                    ReminderSchedule.EventsChannel, "seasonal-events"));
            }
        }

        foreach (var item in JsonSerializer.Deserialize<List<MyEventDay>>(Preferences.Default.Get("rem_my_events", "[]")) ?? [])
        {
            if (ReminderSchedule.EveningBefore(now, item.Date) is not { } at) continue;
            alarms.Add(new LocalAlarm(int.Parse(item.Id[..7], NumberStyles.HexNumber, CultureInfo.InvariantCulture), at, string.Format(AppStrings.NhacChuyenThatFormat, item.Title),
                AppStrings.NhacChuyenThatNoiDung, ReminderSchedule.StudyChannel, $"event?id={item.Id}"));
        }

        return alarms;
    }
}
