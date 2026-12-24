using VinaFlash.Mobile.Resources.Strings;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;

namespace VinaFlash.Mobile.ViewModels;

/// <summary>Một hàng trên lộ trình.</summary>
public sealed record RoadItem(RoadNode Node, bool ChestOpened, bool ShowMascot);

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
            var items = RoadmapBuilder.Build(detail)
                .Select(n => new RoadItem(n,
                    n.Kind == RoadNodeKind.Chest && opened.Contains(n.UnitId),
                    n.Kind == RoadNodeKind.Lesson && (n.IsCurrent || (n.Index == 1 && n.UnitNumber % 2 == 1))))
                .ToList();

            // Không dựng lại danh sách khi chẳng có gì đổi, để giữ vị trí cuộn
            if (!items.SequenceEqual(Items)) Items = items;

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
