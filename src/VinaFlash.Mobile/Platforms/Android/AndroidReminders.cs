using VinaFlash.Mobile.Resources.Strings;
using Android.App;
using Android.Content;
using VinaFlash.Application.Notifications;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Android;

/// <summary>Hẹn giờ bằng AlarmManager (không chính xác tuyệt đối, không cần quyền báo thức) và hiện thông báo.</summary>
public static class AndroidReminders
{
    public const string RouteExtra = "vf_open";

    private static Context Context => global::Android.App.Application.Context;

    public static void Schedule(LocalAlarm alarm)
    {
        if (Context.GetSystemService(Context.AlarmService) is not AlarmManager manager) return;
        var intent = new Intent(Context, typeof(ReminderReceiver));
        intent.PutExtra("id", alarm.Id);
        intent.PutExtra("title", alarm.Title);
        intent.PutExtra("body", alarm.Body);
        intent.PutExtra("channel", alarm.Channel);
        intent.PutExtra("route", alarm.Route);
        var pending = Pending(alarm.Id, intent);
        long at = alarm.At.ToUnixTimeMilliseconds();
        if (OperatingSystem.IsAndroidVersionAtLeast(23)) manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, at, pending);
        else manager.Set(AlarmType.RtcWakeup, at, pending);
    }

    public static void Cancel(int id)
    {
        if (Context.GetSystemService(Context.AlarmService) is not AlarmManager manager) return;
        manager.Cancel(Pending(id, new Intent(Context, typeof(ReminderReceiver))));
    }

    private static PendingIntent Pending(int id, Intent intent)
    {
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(23)) flags |= PendingIntentFlags.Immutable;
        return PendingIntent.GetBroadcast(Context, id, intent, flags)!;
    }

    /// <summary>Bốn kênh riêng để người dùng tắt từng loại trong cài đặt hệ thống.</summary>
    public static void CreateChannels()
    {
        if (!OperatingSystem.IsAndroidVersionAtLeast(26)) return;
        if (Context.GetSystemService(Context.NotificationService) is not NotificationManager manager) return;
        foreach (var (id, name) in new[]
        {
            (ReminderSchedule.StudyChannel, AppStrings.NhacHoc), (ReminderSchedule.FriendsChannel, AppStrings.TabSocial),
            (ReminderSchedule.EventsChannel, AppStrings.EventBadgeName), (ReminderSchedule.LeagueChannel, AppStrings.TabLeague)
        })
        {
            manager.CreateNotificationChannel(new NotificationChannel(id, name, NotificationImportance.Default));
        }
    }

    public static void Show(int id, string channel, string? title, string? body, string route)
    {
        if (Context.GetSystemService(Context.NotificationService) is not NotificationManager manager) return;
        CreateChannels();

        Notification.Builder builder;
        if (OperatingSystem.IsAndroidVersionAtLeast(26))
        {
            builder = new Notification.Builder(Context, channel);
        }
        else
        {
#pragma warning disable CA1422
            builder = new Notification.Builder(Context);
#pragma warning restore CA1422
        }

        var open = new Intent(Context, typeof(MainActivity));
        open.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop | ActivityFlags.NewTask);
        open.PutExtra(RouteExtra, route);
        var flags = PendingIntentFlags.UpdateCurrent;
        if (OperatingSystem.IsAndroidVersionAtLeast(23)) flags |= PendingIntentFlags.Immutable;
        builder.SetContentIntent(PendingIntent.GetActivity(Context, id, open, flags));

        builder.SetSmallIcon(Context.ApplicationInfo!.Icon)
            .SetContentTitle(title)
            .SetContentText(body)
            .SetStyle(new Notification.BigTextStyle().BigText(body))
            .SetAutoCancel(true);
        manager.Notify(id, builder.Build());
    }
}

[BroadcastReceiver(Enabled = true, Exported = false)]
public sealed class ReminderReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (intent is null) return;
        int id = intent.GetIntExtra("id", 0);
        bool aboutStudying = id is Reminders.DailyId or Reminders.StreakId;
        if (!(aboutStudying && Reminders.StudiedToday))
        {
            AndroidReminders.Show(id, intent.GetStringExtra("channel") ?? ReminderSchedule.StudyChannel,
                intent.GetStringExtra("title"), intent.GetStringExtra("body"), intent.GetStringExtra("route") ?? "//learn");
        }

        // Báo thức chỉ kêu một lần: đặt lại cho lần sau
        Reminders.Reschedule();
    }
}

/// <summary>Android xóa mọi báo thức khi tắt máy hoặc cập nhật app, nên phải dựng lại.</summary>
[BroadcastReceiver(Enabled = true, Exported = true)]
[IntentFilter([Intent.ActionBootCompleted, Intent.ActionMyPackageReplaced, "android.intent.action.TIME_SET", Intent.ActionTimezoneChanged])]
public sealed class BootReceiver : BroadcastReceiver
{
    public override void OnReceive(Context? context, Intent? intent) => Reminders.Reschedule();
}
