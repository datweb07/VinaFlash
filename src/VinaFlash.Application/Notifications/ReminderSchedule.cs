using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Notifications;

/// <summary>Quy tắc giờ nhắc trên máy và nơi mở khi chạm vào thông báo. Thuần logic để kiểm thử được.</summary>
public static class ReminderSchedule
{
    public const string StudyChannel = "study";
    public const string FriendsChannel = "friends";
    public const string EventsChannel = "events";
    public const string LeagueChannel = "league";

    private static readonly TimeOnly StreakTime = new(21, 0);

    /// <summary>Lần nhắc học kế tiếp. Hôm nay đã học thì bỏ qua hôm nay.</summary>
    public static DateTimeOffset NextDaily(DateTimeOffset now, TimeOnly time, bool studiedToday)
    {
        var today = new DateTimeOffset(now.Year, now.Month, now.Day, time.Hour, time.Minute, 0, now.Offset);
        return today > now && !studiedToday ? today : today.AddDays(1);
    }

    /// <summary>
    /// Các lần nhắc học của nhiều ngày tới. Dùng cho máy không cho app chạy lúc tới giờ (iPhone, Mac) nên phải hẹn sẵn
    /// từng ngày; mỗi lần mở app hoặc học xong thì hẹn lại từ đầu.
    /// </summary>
    public static IReadOnlyList<DateTimeOffset> DailyAhead(DateTimeOffset now, TimeOnly time, bool studiedToday, int days)
    {
        var first = NextDaily(now, time, studiedToday);
        return Enumerable.Range(0, Math.Max(0, days)).Select(i => first.AddDays(i)).ToList();
    }

    /// <summary>
    /// Nhắc giữ chuỗi vào tối ngày ngay sau lần học cuối, khi chuỗi từ 2 ngày. Không lặp lại:
    /// qua ngày đó thì chuỗi đã đứt, nhắc "giữ chuỗi" nữa là sai.
    /// </summary>
    public static DateTimeOffset? StreakReminder(DateTimeOffset now, DateOnly? lastStudy, int streak)
    {
        if (streak < 2 || lastStudy is not { } day) return null;
        var at = new DateTimeOffset(day.AddDays(1).ToDateTime(StreakTime), now.Offset);
        return at > now ? at : null;
    }

    /// <summary>Bảy giờ tối hôm trước một việc đã hẹn ngày; null nếu giờ đó đã qua.</summary>
    /// <param name="day">Ngày diễn ra, dạng yyyy-MM-dd.</param>
    public static DateTimeOffset? EveningBefore(DateTimeOffset now, string day)
    {
        if (!DateOnly.TryParseExact(day, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var date)) return null;
        var at = new DateTimeOffset(date.AddDays(-1).ToDateTime(new TimeOnly(19, 0)), now.Offset);
        return at > now ? at : null;
    }

    public static string ChannelOf(NotificationCategory category) => category switch
    {
        NotificationCategory.FriendRequest or NotificationCategory.GiftReceived or
        NotificationCategory.FeedReaction or NotificationCategory.FriendNudge => FriendsChannel,
        NotificationCategory.SeasonalEvent => EventsChannel,
        NotificationCategory.LeagueWeeklyResult => LeagueChannel,
        _ => StudyChannel
    };

    public static string RouteOf(NotificationCategory category) => category switch
    {
        NotificationCategory.FriendRequest or NotificationCategory.FeedReaction => "//social",
        NotificationCategory.GiftReceived or NotificationCategory.FriendNudge => "friend-engagement",
        NotificationCategory.SeasonalEvent => "seasonal-events",
        NotificationCategory.LeagueWeeklyResult => "//league",
        _ => "//learn"
    };
}
