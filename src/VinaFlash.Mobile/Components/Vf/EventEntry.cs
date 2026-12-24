using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;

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
        Loaded += async (_, _) =>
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
        };
        Unloaded += (_, _) => { if (_home is not null) _home.Changed -= OnChanged; };
    }

    public bool AsBadge { get; set; }

    private void OnChanged(object? sender, HomeDto? home) => MainThread.BeginInvokeOnMainThread(() => Show(home));

    private void Show(HomeDto? home)
    {
        var active = (home?.ActiveEvents ?? [])
            .Where(e => !e.IsEmergencyDisabled && e.EndsAtUtc > DateTime.UtcNow)
            .OrderByDescending(e => e.Priority)
            .Take(AsBadge ? 2 : 1)
            .ToList();
        IsVisible = active.Count > 0;
        if (active.Count == 0) return;

        var open = new Command(() => _ = Shell.Current.GoToAsync("seasonal-events"));
        var stack = new VerticalStackLayout { Spacing = 8 };
        foreach (var item in active)
        {
            stack.Add(AsBadge
                ? new EventBadge { EventName = item.Name, EndsAtUtc = item.EndsAtUtc, Command = open }
                : new ListRow { IconSource = "chest_ready.png", Title = item.Name, Command = open });
        }

        Content = stack;
    }
}
