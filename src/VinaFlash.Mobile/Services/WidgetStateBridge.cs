namespace VinaFlash.Mobile.Services;

/// <summary>
/// Cầu nối nhẹ cập nhật dữ liệu Streak & Mục tiêu ngày sang Android Home Screen Widget (SharedPreferences)
/// mà không cần khởi chạy toàn bộ MAUI/SQLite trong tiến trình Widget.
/// </summary>
public static class WidgetStateBridge
{
    public const string PrefsName = "vinaflash_widget_prefs";
    public const string KeyStreak = "streak";
    public const string KeyTodayXp = "today_xp";
    public const string KeyDailyGoalXp = "daily_goal_xp";
    public const string KeyStreakValidThrough = "streak_valid_through";
    public const string KeySnapshotDate = "snapshot_date";
    public const string KeyEventText = "event_text";
    public const string KeyEventId = "event_id";
    public const string KeyEventDay = "event_day";
    public const string DateFormat = "yyyy-MM-dd";

    public static void UpdateWidgetSnapshot(int streak, int todayXp, int dailyGoalXp, DateOnly? streakValidThrough)
    {
#if ANDROID
        try
        {
            var context = Android.App.Application.Context;
            var prefs = context.GetSharedPreferences(PrefsName, Android.Content.FileCreationMode.Private);
            using var editor = prefs?.Edit();
            if (editor is not null)
            {
                editor.PutInt(KeyStreak, Math.Max(0, streak));
                editor.PutInt(KeyTodayXp, Math.Max(0, todayXp));
                editor.PutInt(KeyDailyGoalXp, Math.Max(10, dailyGoalXp));
                // Widget tự vẽ lại khi app không mở, nên phải biết số liệu còn đúng tới ngày nào
                editor.PutString(KeyStreakValidThrough, streakValidThrough?.ToString(DateFormat, System.Globalization.CultureInfo.InvariantCulture));
                editor.PutString(KeySnapshotDate, DateTime.Now.ToString(DateFormat, System.Globalization.CultureInfo.InvariantCulture));
                editor.Apply();
            }

            Redraw(context);
        }
        catch
        {
            // Bỏ qua an toàn nếu thiết bị không hỗ trợ AppWidget
        }
#endif
    }

    /// <summary>Việc thật sắp tới, để tiện ích có dòng mở thẳng Phao. Null thì dòng đó biến mất.</summary>
    public static void UpdateNextEvent(string? text, string? id, string? day)
    {
#if ANDROID
        try
        {
            var context = Android.App.Application.Context;
            using var editor = context.GetSharedPreferences(PrefsName, Android.Content.FileCreationMode.Private)?.Edit();
            if (editor is null) return;
            editor.PutString(KeyEventText, text);
            editor.PutString(KeyEventId, id);
            editor.PutString(KeyEventDay, day);
            editor.Apply();
            Redraw(context);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message); // máy không có tiện ích thì bỏ qua
        }
#endif
    }

#if ANDROID
    private static void Redraw(Android.Content.Context context)
    {
        var intent = new Android.Content.Intent(context, typeof(Platforms.Android.Widgets.VinaFlashStreakWidgetProvider));
        intent.SetAction(Android.Appwidget.AppWidgetManager.ActionAppwidgetUpdate);
        var mgr = Android.Appwidget.AppWidgetManager.GetInstance(context);
        var ids = mgr?.GetAppWidgetIds(new Android.Content.ComponentName(context, Java.Lang.Class.FromType(typeof(Platforms.Android.Widgets.VinaFlashStreakWidgetProvider))));
        if (ids is { Length: > 0 })
        {
            intent.PutExtra(Android.Appwidget.AppWidgetManager.ExtraAppwidgetIds, ids);
            context.SendBroadcast(intent);
        }
    }
#endif
}
