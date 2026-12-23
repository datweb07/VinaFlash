using FluentAssertions;
using VinaFlash.Application.Social;

namespace VinaFlash.Tests.Unit;

public sealed class FriendEngagementPolicyTests
{
    [Fact]
    public void FriendStreak_AcrossDifferentTimezones_ShouldIncrementFairlyWhenBothStudyOnOwnLocalDay()
    {
        // Alice ở VN (UTC+7), Bob ở LA (UTC-8, lệch 15 giờ).
        // Ngày 1: Alice học 23/12 trước, Bob chưa học -> chưa tăng
        var step1 = FriendEngagementPolicy.EvaluateFriendStreakStudy(
            lastCompletedSharedDate: null,
            currentStreak: 0,
            longestStreak: 0,
            userALastLocalDate: new DateOnly(2026, 12, 23),
            userBLastLocalDate: null);
        step1.DidIncrement.Should().BeFalse();
        step1.NewStreak.Should().Be(0);

        // 15 giờ sau, Bob học trong ngày 23/12 theo giờ LA (lúc này VN đã là 24/12) -> cả 2 đã hoàn thành 23/12 -> Streak = 1
        var step2 = FriendEngagementPolicy.EvaluateFriendStreakStudy(
            lastCompletedSharedDate: step1.NewLastCompletedSharedDate,
            currentStreak: step1.NewStreak,
            longestStreak: step1.NewLongestStreak,
            userALastLocalDate: new DateOnly(2026, 12, 23),
            userBLastLocalDate: new DateOnly(2026, 12, 23));
        step2.DidIncrement.Should().BeTrue();
        step2.WasReset.Should().BeFalse();
        step2.NewStreak.Should().Be(1);
        step2.NewLastCompletedSharedDate.Should().Be(new DateOnly(2026, 12, 23));

        // Bob học thêm bài thứ 2 trong cùng ngày 23/12 -> idempotent, không tăng 2 lần
        var duplicateSameDay = FriendEngagementPolicy.EvaluateFriendStreakStudy(
            lastCompletedSharedDate: step2.NewLastCompletedSharedDate,
            currentStreak: step2.NewStreak,
            longestStreak: step2.NewLongestStreak,
            userALastLocalDate: new DateOnly(2026, 12, 23),
            userBLastLocalDate: new DateOnly(2026, 12, 23));
        duplicateSameDay.DidIncrement.Should().BeFalse();
        duplicateSameDay.NewStreak.Should().Be(1);

        // Ngày kế tiếp 24/12 cả hai cùng học -> Streak = 2
        var day2 = FriendEngagementPolicy.EvaluateFriendStreakStudy(
            lastCompletedSharedDate: step2.NewLastCompletedSharedDate,
            currentStreak: step2.NewStreak,
            longestStreak: step2.NewLongestStreak,
            userALastLocalDate: new DateOnly(2026, 12, 24),
            userBLastLocalDate: new DateOnly(2026, 12, 24));
        day2.DidIncrement.Should().BeTrue();
        day2.NewStreak.Should().Be(2);
        day2.NewLongestStreak.Should().Be(2);

        // Bỏ lỡ ngày 25/12, đến 26/12 mới học lại -> Reset nhẹ nhàng về 1, giữ LongestStreak = 2
        var afterGap = FriendEngagementPolicy.EvaluateFriendStreakStudy(
            lastCompletedSharedDate: day2.NewLastCompletedSharedDate,
            currentStreak: day2.NewStreak,
            longestStreak: day2.NewLongestStreak,
            userALastLocalDate: new DateOnly(2026, 12, 26),
            userBLastLocalDate: new DateOnly(2026, 12, 26));
        afterGap.WasReset.Should().BeTrue();
        afterGap.NewStreak.Should().Be(1);
        afterGap.NewLongestStreak.Should().Be(2);
    }

    [Fact]
    public void EffectiveFriendStreak_ShouldShowGentleResetMessageWhenMissedMoreThanOneDay()
    {
        var view = FriendEngagementPolicy.GetEffectiveFriendStreak(
            lastCompletedSharedDate: new DateOnly(2026, 12, 20),
            storedStreak: 9,
            todayLocalA: new DateOnly(2026, 12, 23),
            todayLocalB: new DateOnly(2026, 12, 22),
            iStudiedToday: false,
            friendStudiedToday: false);

        view.EffectiveStreak.Should().Be(0);
        view.IsBroken.Should().BeTrue();
        view.GentleMessage.Should().Contain("tạm nghỉ");
    }

    [Fact]
    public void NudgeCooldown_ShouldEnforce12HourLimit()
    {
        var now = new DateTime(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

        FriendEngagementPolicy.CanNudge(null, now).Should().BeTrue();
        FriendEngagementPolicy.CanNudge(now.AddHours(-6), now).Should().BeFalse();
        FriendEngagementPolicy.CanNudge(now.AddHours(-12), now).Should().BeTrue();
    }

    [Fact]
    public void GiftAntiFarmPolicy_ShouldRejectAltAccounts_DuplicatePair_AndDailyCaps()
    {
        var valid = new FriendEngagementPolicy.GiftEligibilityCheck(
            IsSelf: false,
            IsAcceptedFriend: true,
            IsBlockedEitherWay: false,
            SenderAccountAge: TimeSpan.FromDays(3),
            SenderCompletedLessons: 2,
            GiftsSentTodayBySender: 0,
            GiftsSentTodayToSameReceiver: 0,
            GiftsReceivedTodayByReceiver: 0);

        FriendEngagementPolicy.ValidateGiftSend(valid).Allowed.Should().BeTrue();

        // Tài khoản phụ mới tạo < 24h -> chặn
        FriendEngagementPolicy.ValidateGiftSend(valid with { SenderAccountAge = TimeSpan.FromHours(2) })
            .ErrorCode.Should().Be("ACCOUNT_TOO_NEW");

        // Tài khoản phụ chưa học bài nào -> chặn
        FriendEngagementPolicy.ValidateGiftSend(valid with { SenderCompletedLessons = 0 })
            .ErrorCode.Should().Be("MIN_LESSONS_REQUIRED");

        // Tặng lặp cùng 1 bạn trong ngày -> chặn
        FriendEngagementPolicy.ValidateGiftSend(valid with { GiftsSentTodayToSameReceiver = 1 })
            .ErrorCode.Should().Be("PAIR_DAILY_LIMIT");

        // Vượt giới hạn gửi/ngày -> chặn
        FriendEngagementPolicy.ValidateGiftSend(valid with { GiftsSentTodayBySender = FriendEngagementPolicy.MaxGiftsSentPerDay })
            .ErrorCode.Should().Be("DAILY_SEND_LIMIT");

        // Vượt giới hạn nhận/ngày -> chặn
        FriendEngagementPolicy.ValidateGiftSend(valid with { GiftsReceivedTodayByReceiver = FriendEngagementPolicy.MaxGiftsReceivedPerDay })
            .ErrorCode.Should().Be("RECEIVER_DAILY_LIMIT");
    }

    [Fact]
    public void FriendsQuest_ShouldComputeIsoWeekKeyAndCombinedCompletion()
    {
        FriendEngagementPolicy.GetIsoWeekKey(new DateTime(2026, 12, 23, 8, 0, 0, DateTimeKind.Utc))
            .Should().Be("2026-W52");

        FriendEngagementPolicy.IsQuestCompleted(120, 79, 200).Should().BeFalse();
        FriendEngagementPolicy.IsQuestCompleted(120, 80, 200).Should().BeTrue();
    }
}
