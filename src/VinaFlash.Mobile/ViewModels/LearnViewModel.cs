using VinaFlash.Mobile.Resources.Strings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>Một hàng trên lộ trình. <paramref name="From"/> là độ lệch của nút phía trên, null nếu không nối với nút nào.</summary>
public sealed record RoadItem(RoadNode Node, bool ChestOpened, bool ShowMascot, double? From = null);

public sealed partial class LearnViewModel : BaseViewModel
{
    private readonly ILocalLearningRepository _learning;
    private readonly ILocalWalletRepository _wallet;
    private readonly IHomeSnapshotService _home;

    [ObservableProperty]
    private IReadOnlyList<RoadItem> _items = [];

    [ObservableProperty]
    private int _streak;

    [ObservableProperty]
    private bool _studiedToday;

    [ObservableProperty]
    private int _coins;

    [ObservableProperty]
    private int _gems;

    [ObservableProperty]
    private bool _isLoadError;

    public LearnViewModel(ILocalLearningRepository learning, ILocalWalletRepository wallet, IHomeSnapshotService home)
    {
        _learning = learning;
        _wallet = wallet;
        _home = home;
        Title = AppStrings.TabLearn;
        _wallet.WalletChanged += (_, w) => MainThread.BeginInvokeOnMainThread(() => (Coins, Gems) = (w.Coins, w.Gems));
    }

    public int CurrentIndex => Items.ToList().FindIndex(i => i.Node.IsCurrent);

    /// <summary>Bài vừa mở khóa mà người học chưa được xem cảnh mở. Ô của bài này vẽ như đang khóa cho tới khi diễn xong.</summary>
    public Guid? PendingUnlock { get; set; }

    /// <summary>Đổi lộ trình đang hiện, ghi nhớ bài vừa mở khóa để diễn.</summary>
    public void Show(IReadOnlyList<RoadItem> items)
    {
        // Không dựng lại danh sách khi chẳng có gì đổi, để giữ vị trí cuộn
        if (items.SequenceEqual(Items)) return;
        if (RoadUnlock.Find([.. Items.Select(i => i.Node)], [.. items.Select(i => i.Node)]) is { } index) PendingUnlock = items[index].Node.LessonId;
        Items = items;
    }

    /// <summary>Người dùng chạm một nút trên lộ trình.</summary>
    public event Action<RoadItem>? NodeTapped;

    [RelayCommand]
    private void Tap(RoadItem item) => NodeTapped?.Invoke(item);

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        IsLoadError = false;
        try
        {
            await _learning.EnsureSeededAsync();
            var stats = await _learning.GetProfileStatsAsync();
            var wallet = await _wallet.GetCachedWalletAsync();
            var today = new XpStreakCalculator().ResolveLocalDate(DateTime.UtcNow, stats.TimeZoneId);
            (Coins, Gems, Streak, StudiedToday) = (wallet.Coins, wallet.Gems, stats.CurrentStreak, stats.LastStudyDateLocal >= today);

            var courses = await _learning.GetCoursesAsync();
            var detail = courses.Count == 0 ? null : await _learning.GetCourseDetailAsync(courses[0].Id);
            if (detail is null)
            {
                IsLoadError = true;
                return;
            }

            var home = await _home.GetCachedAsync();
            var opened = (home?.OpenedChestUnitIds ?? []).ToHashSet();
            var nodes = RoadmapBuilder.Build(detail);
            Show(nodes
                .Select((n, i) => new RoadItem(n,
                    n.Kind == RoadNodeKind.Chest && opened.Contains(n.UnitId),
                    n.Kind == RoadNodeKind.Lesson && (n.IsCurrent || (n.Index == 1 && n.UnitNumber % 2 == 1)),
                    i > 0 && n.Kind != RoadNodeKind.Unit && nodes[i - 1].Kind != RoadNodeKind.Unit ? nodes[i - 1].Offset : null))
                .ToList());

            // Máy chủ biết chuỗi mới hơn khi người dùng học trên thiết bị khác
            if (home is not null && DateTime.UtcNow - home.GeneratedAtUtc < TimeSpan.FromHours(1))
            {
                Streak = Math.Max(Streak, home.Streak);
                StudiedToday |= home.StudiedToday;
            }
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine(ex.Message);
            IsLoadError = Items.Count == 0;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
