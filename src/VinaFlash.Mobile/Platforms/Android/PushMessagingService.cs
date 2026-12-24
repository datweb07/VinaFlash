using Android.App;
using Android.Content;
using Firebase.Messaging;
using VinaFlash.Application.Notifications;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>Nhận tin đẩy FCM (chỉ phần dữ liệu) và tự dựng thông báo đúng kênh, đúng màn hình.</summary>
[Service(Exported = false)]
[IntentFilter(["com.google.firebase.MESSAGING_EVENT"])]
public sealed class PushMessagingService : FirebaseMessagingService
{
    public override void OnMessageReceived(RemoteMessage message)
    {
        var data = message.Data;
        if (!data.TryGetValue("title", out var title) || !data.TryGetValue("body", out var body)) return;
        var category = data.TryGetValue("category", out var raw) && Enum.TryParse<NotificationCategory>(raw, out var parsed)
            ? parsed
            : NotificationCategory.Announcement;
        AndroidReminders.Show(HashCode.Combine(category, title, body), ReminderSchedule.ChannelOf(category),
            title, body, ReminderSchedule.RouteOf(category));
    }

    public override void OnNewToken(string token) => _ = PushRegistration.RegisterAsync(token);
}
