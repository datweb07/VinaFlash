using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.Components;

/// <summary>
/// Lối vào sự kiện theo mùa: huy hiệu nổi (trang Học, tối đa hai) hoặc dòng banner (trang Nhiệm vụ).
/// Không có sự kiện thì ẩn hẳn. Dữ liệu lấy từ bản lưu trang chủ nên hiện ngay, cả khi mất mạng.
/// </summary>
public sealed class EventEntry : ContentView
{
    private IHomeSnapshotService? _home;

    public EventEntry()
    {
        IsVisible = false;
        Loaded += (_, _) => Safely.Run(async () =>
        {
            _home = IPlatformApplication.Current?.Services.GetService<IHomeSnapshotService>();
            if (_home is null) return;
            _home.Changed -= OnChanged;
            _home.Changed += OnChanged;
            try
            {
                Show(await _home.GetCachedAsync());
                Show(await _home.RefreshAsync());
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }
        });
        Unloaded += (_, _) => { if (_home is not null) _home.Changed -= OnChanged; };
    }

    public bool AsBadge { get; set; }

    /// <summary>Giới thiệu đúng một lần khi sự kiện bắt đầu.</summary>
    private static async Task IntroduceAsync(SeasonalEventSummaryDto item)
    {
        string key = $"event_intro_{item.EventId:N}";
        if (item.EndsAtUtc <= DateTime.UtcNow || Preferences.Default.Get(key, false)) return;
        var dialogs = IPlatformApplication.Current?.Services.GetService<IVfDialogService>();
        // Dữ liệu về muộn khi người học đã vào bài hoặc đang có hộp khác: để lần sau hãy giới thiệu
        if (dialogs is null || AppShell.Main is not { CurrentPage: Views.LearnPage, Navigation.ModalStack.Count: 0 }) return;
        Preferences.Default.Set(key, true);
        if (await dialogs.ConfirmAsync(item.Name, item.Theme.BannerSubtitle, "Xem ngay", AppStrings.Later))
        {
            await AppShell.Main.GoToAsync("seasonal-events");
        }
    }

    private void OnChanged(object? sender, HomeDto? home) => MainThread.BeginInvokeOnMainThread(() => Show(home));

    private void Show(HomeDto? home)
    {
        if (home is not null)
        {
            Reminders.SyncEvents(home.ActiveEvents ?? []);
            if (home.StudiedToday) Reminders.MarkStudied(home.Streak);
        }

        var active = (home?.ActiveEvents ?? [])
            .Where(e => !e.IsEmergencyDisabled && e.EndsAtUtc + SeasonalEventPolicy.ClaimGrace > DateTime.UtcNow)
            .OrderByDescending(e => e.Priority)
            .Take(AsBadge ? 2 : 1)
            .ToList();
        IsVisible = active.Count > 0;
        if (active.Count == 0) return;

        var open = new Command(() => _ = AppShell.Main.GoToAsync("seasonal-events"));
        var stack = new VerticalStackLayout { Spacing = 8 };
        foreach (var item in active)
        {
            stack.Add(AsBadge
                ? new EventBadge { EventName = item.Name, EndsAtUtc = item.EndsAtUtc, Command = open }
                : new ListRow { IconSource = VfIcons.Chest, Title = item.Name, Command = open });
        }

        Content = stack;
        if (AsBadge) _ = IntroduceAsync(active[0]);
    }
}
