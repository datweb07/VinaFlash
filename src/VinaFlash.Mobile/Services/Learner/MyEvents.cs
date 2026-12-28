using System.Globalization;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Learner.Events;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services;

/// <summary>Đưa ngày của chuyện thật tới lời nhắc và tiện ích ngoài màn hình. Hai nơi đó chạy khi app đã đóng nên không đọc được kho dữ liệu.</summary>
public static class MyEvents
{
    private const string RemindKey = "rem_my_events_on";

    public static bool Reminds => Preferences.Default.Get(RemindKey, false);

    public static async Task RemindAsync(bool on, EventService events)
    {
        Preferences.Default.Set(RemindKey, on);
        await RefreshAsync(events);
    }

    /// <summary>Gọi khi thêm, xóa, đổi việc hoặc khi mở app.</summary>
    public static async Task RefreshAsync(EventService events)
    {
        bool open = IPlatformApplication.Current!.Services.GetRequiredService<Learner.LearnerGate>().IsOn(LearnerFeatures.RealEvent);
        var coming = open ? (await events.ListAsync()).Where(e => !e.Value.Closed && e.Value.Day >= events.Today).ToList() : [];
        Reminders.SetMyEvents(Reminds ? coming.Select(e => new MyEventDay(e.Key, Situations.Find(e.Value.Situation)!.Title, e.Value.Date)) : []);
        var next = coming.FirstOrDefault();
        WidgetStateBridge.UpdateNextEvent(next is null ? null : string.Format(AppStrings.PhaoChoFormat, Situations.Find(next.Value.Situation)!.Title.ToLower(CultureInfo.CurrentCulture)), next?.Key, next?.Value.Date);
    }
}

public sealed record MyEventDay(string Id, string Title, string Date);
