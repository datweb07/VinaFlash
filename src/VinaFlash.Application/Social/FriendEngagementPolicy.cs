using System.Globalization;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Social;

/// <summary>
/// Chính sách chống farm quà đa tài khoản, tính Friend Streak công bằng qua nhiều múi giờ,
/// và tính tiến độ Friends Quest thuần Application (0 dependency DB/UI).
/// </summary>
public static class FriendEngagementPolicy
{
    public const int MaxGiftsSentPerDay = 3;
    public const int MaxGiftsReceivedPerDay = 5;
    public const int MaxGiftsPerPairPerDay = 1;
    public const int MinSenderAccountAgeHours = 24;
    public const int MinSenderCompletedLessons = 1;
    public const int DefaultWeeklyQuestTargetXp = 200;
    public static readonly TimeSpan NudgeCooldown = TimeSpan.FromHours(12);

    public sealed record GiftEligibilityCheck(
        bool IsSelf,
        bool IsAcceptedFriend,
        bool IsBlockedEitherWay,
        TimeSpan SenderAccountAge,
        int SenderCompletedLessons,
        int GiftsSentTodayBySender,
        int GiftsSentTodayToSameReceiver,
        int GiftsReceivedTodayByReceiver);

    public sealed record FriendStreakUpdateResult(
        int NewStreak,
        int NewLongestStreak,
        DateOnly? NewLastCompletedSharedDate,
        bool DidIncrement,
        bool WasReset);

    public sealed record EffectiveFriendStreakView(
        int EffectiveStreak,
        bool IsAtRisk,
        bool IsBroken,
        string GentleMessage);

    public static (bool Allowed, string? ErrorCode, string? ErrorMessage) ValidateGiftSend(GiftEligibilityCheck check)
    {
        if (check.IsSelf)
        {
            return (false, "SELF_GIFT", "Không thể tự tặng quà cho chính mình.");
        }

        if (check.IsBlockedEitherWay || !check.IsAcceptedFriend)
        {
            return (false, "NOT_FRIENDS", "Chỉ có thể tặng quà cho người đã kết bạn.");
        }

        // Chống tạo tài khoản phụ (alt-account) mới tinh để farm quà dồn về tài khoản chính
        if (check.SenderAccountAge < TimeSpan.FromHours(MinSenderAccountAgeHours))
        {
            return (false, "ACCOUNT_TOO_NEW", $"Tài khoản cần hoạt động ít nhất {MinSenderAccountAgeHours} giờ trước khi gửi quà.");
        }

        if (check.SenderCompletedLessons < MinSenderCompletedLessons)
        {
            return (false, "MIN_LESSONS_REQUIRED", "Hãy hoàn thành ít nhất 1 bài học trước khi gửi quà cho bạn bè.");
        }

        if (check.GiftsSentTodayBySender >= MaxGiftsSentPerDay)
        {
            return (false, "DAILY_SEND_LIMIT", $"Bạn đã đạt giới hạn tặng tối đa {MaxGiftsSentPerDay} món quà hôm nay.");
        }

        if (check.GiftsSentTodayToSameReceiver >= MaxGiftsPerPairPerDay)
        {
            return (false, "PAIR_DAILY_LIMIT", "Bạn đã tặng quà cho người bạn này hôm nay rồi. Hẹn ngày mai nhé!");
        }

        if (check.GiftsReceivedTodayByReceiver >= MaxGiftsReceivedPerDay)
        {
            return (false, "RECEIVER_DAILY_LIMIT", "Hộp thư quà của bạn ấy đã đủ hạn mức nhận hôm nay.");
        }

        return (true, null, null);
    }

    public static string ResolvePresetMessage(string? presetCode) => presetCode?.Trim().ToLowerInvariant() switch
    {
        "msg_congrats" => "Chúc mừng thành tích mới của bạn! 🎉",
        "msg_good_luck" => "Chúc bạn học tiếng Anh thật vui mỗi ngày! 🌟",
        "msg_streak_save" => "Giữ vững chuỗi học chung của tụi mình nhé! 🔥",
        _ => "Cố lên nhé! Hôm nay cùng học tiếng Anh nào! 💪"
    };

    /// <summary>
    /// Tính cập nhật Friend Streak công bằng khi hai người ở hai múi giờ khác nhau:
    /// Mỗi người chỉ cần học trong ngày lịch địa phương của chính mình; ngày chung hoàn thành D = Min(DateA, DateB).
    /// </summary>
    public static FriendStreakUpdateResult EvaluateFriendStreakStudy(
        DateOnly? lastCompletedSharedDate,
        int currentStreak,
        int longestStreak,
        DateOnly? userALastLocalDate,
        DateOnly? userBLastLocalDate)
    {
        if (!userALastLocalDate.HasValue || !userBLastLocalDate.HasValue)
        {
            return new FriendStreakUpdateResult(currentStreak, longestStreak, lastCompletedSharedDate, false, false);
        }

        DateOnly sharedDate = userALastLocalDate.Value <= userBLastLocalDate.Value
            ? userALastLocalDate.Value
            : userBLastLocalDate.Value;

        if (lastCompletedSharedDate.HasValue && sharedDate <= lastCompletedSharedDate.Value)
        {
            return new FriendStreakUpdateResult(currentStreak, longestStreak, lastCompletedSharedDate, false, false);
        }

        if (!lastCompletedSharedDate.HasValue)
        {
            int next = 1;
            return new FriendStreakUpdateResult(next, Math.Max(longestStreak, next), sharedDate, true, false);
        }

        int gapDays = sharedDate.DayNumber - lastCompletedSharedDate.Value.DayNumber;
        if (gapDays == 1)
        {
            int next = currentStreak + 1;
            return new FriendStreakUpdateResult(next, Math.Max(longestStreak, next), sharedDate, true, false);
        }

        // Bỏ lỡ >= 1 ngày chung -> khởi động lại nhẹ nhàng từ 1
        return new FriendStreakUpdateResult(1, Math.Max(longestStreak, 1), sharedDate, true, true);
    }

    public static EffectiveFriendStreakView GetEffectiveFriendStreak(
        DateOnly? lastCompletedSharedDate,
        int storedStreak,
        DateOnly todayLocalA,
        DateOnly todayLocalB,
        bool iStudiedToday,
        bool friendStudiedToday)
    {
        if (!lastCompletedSharedDate.HasValue || storedStreak <= 0)
        {
            return new EffectiveFriendStreakView(
                0,
                IsAtRisk: false,
                IsBroken: false,
                GentleMessage: "Cả hai cùng học hôm nay để bắt đầu chuỗi bạn bè nhé!");
        }

        DateOnly minToday = todayLocalA <= todayLocalB ? todayLocalA : todayLocalB;
        int daysSinceLastShared = minToday.DayNumber - lastCompletedSharedDate.Value.DayNumber;

        if (daysSinceLastShared > 1)
        {
            return new EffectiveFriendStreakView(
                0,
                IsAtRisk: false,
                IsBroken: true,
                GentleMessage: "Chuỗi học chung tạm nghỉ mất rồi - không sao cả, cùng học hôm nay để bắt đầu chuỗi mới nhé!");
        }

        if (iStudiedToday && friendStudiedToday)
        {
            return new EffectiveFriendStreakView(
                storedStreak,
                IsAtRisk: false,
                IsBroken: false,
                GentleMessage: $"Tuyệt vời! Cả hai đã giữ vững chuỗi {storedStreak} ngày hôm nay 🔥");
        }

        if (iStudiedToday && !friendStudiedToday)
        {
            return new EffectiveFriendStreakView(
                storedStreak,
                IsAtRisk: true,
                IsBroken: false,
                GentleMessage: "Bạn đã học xong! Nhắc nhẹ người bạn cùng giữ chuỗi hôm nay nhé.");
        }

        return new EffectiveFriendStreakView(
            storedStreak,
            IsAtRisk: true,
            IsBroken: false,
            GentleMessage: "Học 1 bài hôm nay để giữ chuỗi bạn bè không bị gián đoạn nhé!");
    }

    public static bool CanNudge(DateTime? lastNudgedAtUtc, DateTime utcNow)
    {
        if (!lastNudgedAtUtc.HasValue) return true;
        return (utcNow - lastNudgedAtUtc.Value) >= NudgeCooldown;
    }

    public static string GetIsoWeekKey(DateTime utcNow)
    {
        int isoYear = ISOWeek.GetYear(utcNow);
        int isoWeek = ISOWeek.GetWeekOfYear(utcNow);
        return $"{isoYear}-W{isoWeek:D2}";
    }

    public static bool IsQuestCompleted(int userAXp, int userBXp, int targetXp) =>
        targetXp > 0 && (userAXp + userBXp) >= targetXp;
}
