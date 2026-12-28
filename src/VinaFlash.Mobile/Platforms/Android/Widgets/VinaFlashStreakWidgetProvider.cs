using VinaFlash.Mobile.Resources.Strings;
using Android.App;
using Android.Appwidget;
using Android.Content;
using Android.Widget;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Platforms.Android.Widgets;

/// <summary>
/// Widget màn hình chính Android thuần (AppWidgetProvider + RemoteViews) hiển thị Streak & Mục tiêu ngày.
/// Giới hạn trong MAUI: Android chỉ hỗ trợ RemoteViews XML gốc (không render được XAML MAUI),
/// và tần suất tự cập nhật tối thiểu của OS là 30 phút (cập nhật tức thì qua WidgetStateBridge khi người học xong bài).
/// </summary>
[BroadcastReceiver(Label = "Chuỗi ngày học", Exported = true)]
[IntentFilter([AppWidgetManager.ActionAppwidgetUpdate])]
[MetaData("android.appwidget.provider", Resource = "@xml/vinaflash_streak_widget_info")]
public sealed class VinaFlashStreakWidgetProvider : AppWidgetProvider
{
    public override void OnUpdate(Context? context, AppWidgetManager? appWidgetManager, int[]? appWidgetIds)
    {
        if (context is null || appWidgetManager is null || appWidgetIds is null) return;

        var prefs = context.GetSharedPreferences(WidgetStateBridge.PrefsName, FileCreationMode.Private);
        int streak = prefs?.GetInt(WidgetStateBridge.KeyStreak, 0) ?? 0;
        int todayXp = prefs?.GetInt(WidgetStateBridge.KeyTodayXp, 0) ?? 0;
        int dailyGoal = prefs?.GetInt(WidgetStateBridge.KeyDailyGoalXp, 20) ?? 20;

        // So sánh chuỗi yyyy-MM-dd theo thứ tự chữ cũng là so sánh theo ngày
        string today = DateTime.Now.ToString(WidgetStateBridge.DateFormat, System.Globalization.CultureInfo.InvariantCulture);
        string? validThrough = prefs?.GetString(WidgetStateBridge.KeyStreakValidThrough, null);
        if (validThrough is not null && string.CompareOrdinal(today, validThrough) > 0) streak = 0;
        string? snapshotDate = prefs?.GetString(WidgetStateBridge.KeySnapshotDate, null);
        if (snapshotDate is not null && snapshotDate != today) todayXp = 0;

        foreach (int widgetId in appWidgetIds)
        {
            var views = new RemoteViews(context.PackageName, Resource.Layout.widget_streak_goal);
            views.SetTextViewText(Resource.Id.widget_streak_text, string.Format(AppStrings.NgayLienTiepFormat, streak));
            views.SetTextViewText(Resource.Id.widget_goal_text, string.Format(AppStrings.MucTieuHomNayXpFormat, todayXp, dailyGoal));

            var launchIntent = context.PackageManager?.GetLaunchIntentForPackage(context.PackageName ?? string.Empty);
            if (launchIntent is not null)
            {
                var pendingIntent = PendingIntent.GetActivity(
                    context,
                    0,
                    launchIntent,
                    PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable);
                views.SetOnClickPendingIntent(Resource.Id.widget_root, pendingIntent);
            }

            // Chỉ hiện trong ba ngày trước việc đó; qua ngày thì tự ẩn dù app không mở
            string? eventText = prefs?.GetString(WidgetStateBridge.KeyEventText, null), eventDay = prefs?.GetString(WidgetStateBridge.KeyEventDay, null);
            string soon = DateTime.Now.AddDays(3).ToString(WidgetStateBridge.DateFormat, System.Globalization.CultureInfo.InvariantCulture);
            bool near = eventText is not null && eventDay is not null && string.CompareOrdinal(eventDay, today) >= 0 && string.CompareOrdinal(eventDay, soon) <= 0;
            views.SetViewVisibility(Resource.Id.widget_event_text, near ? global::Android.Views.ViewStates.Visible : global::Android.Views.ViewStates.Gone);
            if (near)
            {
                views.SetTextViewText(Resource.Id.widget_event_text, eventText);
                var open = new Intent(context, typeof(MainActivity));
                open.SetFlags(ActivityFlags.SingleTop | ActivityFlags.ClearTop | ActivityFlags.NewTask);
                open.PutExtra(AndroidReminders.RouteExtra, $"phao?id={prefs?.GetString(WidgetStateBridge.KeyEventId, null)}");
                views.SetOnClickPendingIntent(Resource.Id.widget_event_text, PendingIntent.GetActivity(context, 1, open, PendingIntentFlags.UpdateCurrent | PendingIntentFlags.Immutable));
            }

            appWidgetManager.UpdateAppWidget(widgetId, views);
        }
    }
}
