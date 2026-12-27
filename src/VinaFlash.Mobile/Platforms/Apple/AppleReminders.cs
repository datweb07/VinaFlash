using Foundation;
using UserNotifications;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Apple;

/// <summary>Lời nhắc do chính máy hẹn, không cần máy chủ và không cần tài khoản nhà phát triển.</summary>
internal static class AppleReminders
{
    private const string RouteKey = "vf_open", IdKey = "vf_id";

    public static async Task<bool> AskAsync()
    {
        var (granted, _) = await UNUserNotificationCenter.Current.RequestAuthorizationAsync(UNAuthorizationOptions.Alert | UNAuthorizationOptions.Sound);
        return granted;
    }

    /// <summary>Bỏ mọi hẹn cũ rồi hẹn lại. Chưa được phép báo thì hệ thống lặng lẽ bỏ qua.</summary>
    public static void Replace(IEnumerable<LocalAlarm> alarms)
    {
        var center = UNUserNotificationCenter.Current;
        center.RemoveAllPendingNotificationRequests();
        foreach (var alarm in alarms)
        {
            var at = alarm.At.LocalDateTime;
            using var content = new UNMutableNotificationContent
            {
                Title = alarm.Title,
                Body = alarm.Body,
                Sound = UNNotificationSound.Default,
                ThreadIdentifier = alarm.Channel,
                UserInfo = NSDictionary.FromObjectsAndKeys(
                    [new NSString(alarm.Route), NSNumber.FromInt32(alarm.Id)],
                    [new NSString(RouteKey), new NSString(IdKey)])
            };
            using var when = new NSDateComponents { Year = at.Year, Month = at.Month, Day = at.Day, Hour = at.Hour, Minute = at.Minute };
            var trigger = UNCalendarNotificationTrigger.CreateTrigger(when, repeats: false);
            center.AddNotificationRequest(UNNotificationRequest.FromIdentifier($"{alarm.Id}@{at:yyyyMMdd}", content, trigger), error =>
            {
                if (error is not null) System.Diagnostics.Debug.WriteLine(error.LocalizedDescription);
            });
        }
    }

    internal sealed class Listener : UNUserNotificationCenterDelegate
    {
        // App đang mở: đã học hôm nay rồi thì thôi, còn lại vẫn hiện như thường
        public override void WillPresentNotification(UNUserNotificationCenter center, UNNotification notification, Action<UNNotificationPresentationOptions> completionHandler)
        {
            int id = (notification.Request.Content.UserInfo[new NSString(IdKey)] as NSNumber)?.Int32Value ?? 0;
            bool needless = id is Reminders.DailyId or Reminders.StreakId && Reminders.StudiedToday;
            completionHandler(needless ? UNNotificationPresentationOptions.None : UNNotificationPresentationOptions.Banner | UNNotificationPresentationOptions.List);
        }

        public override void DidReceiveNotificationResponse(UNUserNotificationCenter center, UNNotificationResponse response, Action completionHandler)
        {
            if (response.IsDefaultAction && response.Notification.Request.Content.UserInfo[new NSString(RouteKey)] is NSString route) App.OpenRoute(route);
            completionHandler();
        }
    }
}
