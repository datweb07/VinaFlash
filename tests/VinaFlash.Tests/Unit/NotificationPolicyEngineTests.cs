using FluentAssertions;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests.Unit;

public sealed class NotificationPolicyEngineTests
{
    private static NotificationPreferenceDto DefaultPrefs() => new(
        DailyReminderEnabled: true,
        DailyReminderTimeLocal: "20:00",
        StreakAtRiskEnabled: true,
        FriendSocialEnabled: true,
        SeasonalEventsEnabled: true,
        LeagueResultsEnabled: true,
        QuietHoursEnabled: true,
        QuietHoursStartLocal: "22:00",
        QuietHoursEndLocal: "07:00",
        MaxNotificationsPerDay: 3,
        TimeZoneId: "Asia/Ho_Chi_Minh");

    [Fact]
    public void IsWithinQuietHours_ShouldHandleMidnightCrossingAccurately()
    {
        var start = new TimeOnly(22, 0);
        var end = new TimeOnly(7, 0);

        NotificationPolicyEngine.IsWithinQuietHours(new TimeOnly(23, 30), start, end).Should().BeTrue();
        NotificationPolicyEngine.IsWithinQuietHours(new TimeOnly(6, 59), start, end).Should().BeTrue();
        NotificationPolicyEngine.IsWithinQuietHours(new TimeOnly(7, 0), start, end).Should().BeFalse();
        NotificationPolicyEngine.IsWithinQuietHours(new TimeOnly(19, 0), start, end).Should().BeFalse();
    }

    [Fact]
    public void EvaluateDispatch_ShouldSuppressStreakAtRiskWhenAlreadyStudiedToday()
    {
        var prefs = DefaultPrefs();
        var evening = new TimeOnly(20, 30);

        NotificationPolicyEngine.EvaluateDispatch(prefs, NotificationCategory.StreakAtRisk, evening, hasStudiedToday: true, notificationsSentToday: 0)
            .SuppressedReason.Should().Be("ALREADY_STUDIED_TODAY");

        NotificationPolicyEngine.EvaluateDispatch(prefs, NotificationCategory.StreakAtRisk, evening, hasStudiedToday: false, notificationsSentToday: 0)
            .Allowed.Should().BeTrue();
    }

    [Fact]
    public void EvaluateDispatch_ShouldEnforceDailyCapAndCategoryToggles()
    {
        var prefs = DefaultPrefs();
        var daytime = new TimeOnly(14, 0);

        // Chặn khi đã đạt trần 3 thông báo/ngày
        NotificationPolicyEngine.EvaluateDispatch(prefs, NotificationCategory.GiftReceived, daytime, false, notificationsSentToday: 3)
            .SuppressedReason.Should().Be("DAILY_CAP_REACHED");

        // Tắt nhóm xã hội -> chặn FriendRequest nhưng vẫn cho SeasonalEvent
        var mutedSocial = prefs with { FriendSocialEnabled = false };
        NotificationPolicyEngine.EvaluateDispatch(mutedSocial, NotificationCategory.FriendRequest, daytime, false, 0)
            .SuppressedReason.Should().Be("CATEGORY_DISABLED");
        NotificationPolicyEngine.EvaluateDispatch(mutedSocial, NotificationCategory.SeasonalEvent, daytime, false, 0)
            .Allowed.Should().BeTrue();
    }
}
