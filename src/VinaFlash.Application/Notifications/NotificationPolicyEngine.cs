using System.Globalization;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Notifications;

/// <summary>
/// Quy tắc thông báo nhẹ nhàng thuần Application (0 dependency DB/UI):
/// - Tôn trọng giờ yên tĩnh (hỗ trợ cả khoảng qua nửa đêm như 22:00-07:00).
/// - Chỉ nhắc "sắp mất streak" khi hôm nay người dùng CHƯA học.
/// - Trần tối đa N thông báo/ngày (mặc định 3) và lời nhắn tích cực, không gây áp lực/xấu hổ.
/// </summary>
public static class NotificationPolicyEngine
{
    public const string FcmFeatureFlagKey = "notifications.fcm.enabled";
    public const int DefaultDailyCap = 3;
    public const int MaxAllowedDailyCap = 5;

    public sealed record DispatchEvaluation(
        bool Allowed,
        string? SuppressedReason);

    public static bool TryParseTime(string? hhmm, out TimeOnly time) =>
        TimeOnly.TryParseExact(hhmm?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out time);

    /// <summary>
    /// Kiểm tra giờ địa phương hiện tại có nằm trong khung giờ yên tĩnh không (hỗ trợ qua nửa đêm 22:00 -> 07:00).
    /// </summary>
    public static bool IsWithinQuietHours(TimeOnly nowLocal, TimeOnly startLocal, TimeOnly endLocal)
    {
        if (startLocal == endLocal) return false;
        if (startLocal < endLocal)
        {
            return nowLocal >= startLocal && nowLocal < endLocal;
        }

        // Khoảng qua nửa đêm (ví dụ 22:00 -> 07:00)
        return nowLocal >= startLocal || nowLocal < endLocal;
    }

    public static DispatchEvaluation EvaluateDispatch(
        NotificationPreferenceDto prefs,
        NotificationCategory category,
        TimeOnly nowLocalTime,
        bool hasStudiedToday,
        int notificationsSentToday)
    {
        if (!IsCategoryEnabled(prefs, category))
        {
            return new DispatchEvaluation(false, "CATEGORY_DISABLED");
        }

        // Chỉ gửi nhắc "sắp mất streak" khi người dùng CHƯA học trong ngày hôm nay
        if (category == NotificationCategory.StreakAtRisk && hasStudiedToday)
        {
            return new DispatchEvaluation(false, "ALREADY_STUDIED_TODAY");
        }

        if (prefs.QuietHoursEnabled &&
            TryParseTime(prefs.QuietHoursStartLocal, out var qStart) &&
            TryParseTime(prefs.QuietHoursEndLocal, out var qEnd) &&
            IsWithinQuietHours(nowLocalTime, qStart, qEnd))
        {
            return new DispatchEvaluation(false, "QUIET_HOURS");
        }

        int cap = Math.Clamp(prefs.MaxNotificationsPerDay, 1, MaxAllowedDailyCap);
        if (notificationsSentToday >= cap)
        {
            return new DispatchEvaluation(false, "DAILY_CAP_REACHED");
        }

        return new DispatchEvaluation(true, null);
    }

    public static bool IsCategoryEnabled(NotificationPreferenceDto prefs, NotificationCategory category) => category switch
    {
        NotificationCategory.DailyReminder => prefs.DailyReminderEnabled,
        NotificationCategory.StreakAtRisk => prefs.StreakAtRiskEnabled,
        NotificationCategory.FriendRequest or
        NotificationCategory.GiftReceived or
        NotificationCategory.FeedReaction or
        NotificationCategory.FriendNudge => prefs.FriendSocialEnabled,
        NotificationCategory.SeasonalEvent => prefs.SeasonalEventsEnabled,
        NotificationCategory.LeagueWeeklyResult => prefs.LeagueResultsEnabled,
        _ => true
    };

    /// <summary>
    /// Nội dung thông báo thân thiện, khích lệ, tuyệt đối không gây áp lực hay làm người học xấu hổ.
    /// </summary>
    public static (string Title, string Body) BuildGentleCopy(NotificationCategory category, string? subjectName = null)
    {
        string who = string.IsNullOrWhiteSpace(subjectName) ? "Một người bạn" : subjectName.Trim();

        return category switch
        {
            NotificationCategory.DailyReminder => (
                "Giờ học tiếng Anh nhẹ nhàng 🌱",
                "Chỉ cần 3 phút luyện tập hôm nay là bạn đã tiến thêm một bước nhỏ rồi!"),
            NotificationCategory.StreakAtRisk => (
                "Giữ ngọn lửa học tập hôm nay nhé 🔥",
                "Hoàn thành 1 bài học ngắn hoặc ôn vài thẻ flashcard để nối dài chuỗi ngày của bạn."),
            NotificationCategory.FriendRequest => (
                "Có lời mời kết bạn mới 👋",
                $"{who} muốn cùng bạn đồng hành học tiếng Anh trên VinaFlash."),
            NotificationCategory.GiftReceived => (
                "Bạn vừa nhận được một hộp quà 🎁",
                $"{who} gửi tặng bạn một món quà cổ vũ - mở hộp thư quà để nhận nhé!"),
            NotificationCategory.FeedReaction => (
                "Bạn nhận được lời cổ vũ mới ❤️",
                $"{who} vừa thả cảm xúc chúc mừng thành tích của bạn."),
            NotificationCategory.FriendNudge => (
                "Lời nhắc nhẹ từ bạn học 👋",
                $"{who} đang giữ chuỗi học chung cùng bạn - rảnh thì làm 1 bài ngắn nhé!"),
            NotificationCategory.SeasonalEvent => (
                "Sự kiện theo mùa mới đã mở 🎉",
                $"Sự kiện {who} vừa bắt đầu với nhiều phần quà giới hạn thú vị."),
            NotificationCategory.LeagueWeeklyResult => (
                "Kết quả giải đấu tuần đã có 🏆",
                "Mở Bảng xếp hạng để xem thứ hạng và nhận phần thưởng cuối tuần của bạn!"),
            NotificationCategory.Announcement => ("VinaFlash", who),
            _ => (
                "VinaFlash",
                "Chúc bạn một ngày học tiếng Anh thật vui!")
        };
    }
}
