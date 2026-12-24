using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Lối vào sự kiện theo mùa: huy hiệu nổi (trang Học) hoặc dòng banner (trang Nhiệm vụ).
/// Không có sự kiện hay không tải được thì ẩn hẳn.
/// </summary>
public sealed class EventEntry : ContentView
{
    public EventEntry()
    {
        IsVisible = false;
        // Đặt trong trang để tải lại mỗi lần trang hiện ra
        Loaded += async (_, _) => await RefreshAsync();
    }

    public bool AsBadge { get; set; }

    private async Task RefreshAsync()
    {
        var api = IPlatformApplication.Current?.Services.GetService<IApiClient>();
        if (api is null) return;

        try
        {
            var result = await api.GetActiveSeasonalEventsAsync();
            var active = result.IsSuccess
                ? result.Value?.ActiveEvents.Where(e => !e.IsEmergencyDisabled && e.EndsAtUtc > DateTime.UtcNow)
                    .OrderByDescending(e => e.Priority).FirstOrDefault()
                : null;
            IsVisible = active is not null;
            if (active is null) return;

            var open = new Command(() => _ = Shell.Current.GoToAsync("seasonal-events"));
            Content = AsBadge
                ? new EventBadge { EventName = active.Name, EndsAtUtc = active.EndsAtUtc, Command = open }
                : new ListRow { IconSource = "chest_ready.png", Title = active.Name, Command = open };
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"{AppStrings.EventBadgeName}: {ex.Message}");
            IsVisible = false;
        }
    }
}
