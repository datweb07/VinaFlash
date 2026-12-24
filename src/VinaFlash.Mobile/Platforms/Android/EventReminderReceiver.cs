using Android.App;
using Android.Content;
using Android.OS;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>
/// Hiện lời nhắc sự kiện đúng giờ đã hẹn. Hẹn giờ không chính xác tuyệt đối (không cần quyền báo thức);
/// khởi động lại máy thì mất hẹn và được đặt lại ở lần mở app sau.
/// </summary>
[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class EventReminderReceiver : BroadcastReceiver
{
    private const string Channel = "seasonal_events";

    public static void Schedule(Guid eventId, DateTimeOffset at, string title, string body)
    {
        var context = global::Android.App.Application.Context;
        if (context.GetSystemService(Context.AlarmService) is not AlarmManager alarms) return;
        var pending = Pending(context, eventId, title, body);
        if (OperatingSystem.IsAndroidVersionAtLeast(23))
        {
            alarms.SetAndAllowWhileIdle(AlarmType.RtcWakeup, at.ToUnixTimeMilliseconds(), pending);
        }
        else
        {
            alarms.Set(AlarmType.RtcWakeup, at.ToUnixTimeMilliseconds(), pending);
        }
    }

    public static void Cancel(Guid eventId)
    {
        var context = global::Android.App.Application.Context;
        if (context.GetSystemService(Context.AlarmService) is not AlarmManager alarms) return;
        alarms.Cancel(Pending(context, eventId, string.Empty, string.Empty));
    }

    private static int RequestCode(Guid eventId) => BitConverter.ToInt32(eventId.ToByteArray(), 0);

    private static PendingIntent Pending(Context context, Guid eventId, string title, string body)
    {
        var intent = new Intent(context, typeof(EventReminderReceiver));
        intent.PutExtra("id", RequestCode(eventId));
        intent.PutExtra("title", title);
        intent.PutExtra("body", body);
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(23)) flags |= PendingIntentFlags.Immutable;
        return PendingIntent.GetBroadcast(context, RequestCode(eventId), intent, flags)!;
    }

    public override void OnReceive(Context? context, Intent? intent)
    {
        if (context is null || intent is null) return;
        if (context.GetSystemService(Context.NotificationService) is not NotificationManager manager) return;

        Notification.Builder builder;
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            manager.CreateNotificationChannel(new NotificationChannel(Channel, "Sự kiện theo mùa", NotificationImportance.Default));
            builder = new Notification.Builder(context, Channel);
        }
        else
        {
#pragma warning disable CA1422
            builder = new Notification.Builder(context);
#pragma warning restore CA1422
        }

        var open = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName!);
        if (open is not null)
        {
            var flags = OperatingSystem.IsAndroidVersionAtLeast(23) ? PendingIntentFlags.Immutable : 0;
            builder.SetContentIntent(PendingIntent.GetActivity(context, 0, open, flags));
        }

        string body = intent.GetStringExtra("body") ?? string.Empty;
        builder.SetSmallIcon(context.ApplicationInfo!.Icon)
            .SetContentTitle(intent.GetStringExtra("title"))
            .SetContentText(body)
            .SetStyle(new Notification.BigTextStyle().BigText(body))
            .SetAutoCancel(true);
        manager.Notify(intent.GetIntExtra("id", 0), builder.Build());
    }
}
