using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed class LeagueTierViewModel
{
    public int TierIndex { get; init; }
    public string Name { get; init; } = string.Empty;
    public int MinXp { get; init; }
    public Color BadgeColor { get; init; } = Colors.Gray;
    public bool IsCurrent { get; init; }
    public bool IsUnlocked { get; init; }
    public bool IsLocked => !IsUnlocked;
    public double Size => IsCurrent ? 58 : 44;
    public double IconSize => IsCurrent ? 28 : 20;
    public double Opacity => IsUnlocked ? 1.0 : 0.45;
    public Color RingColor => IsCurrent ? BadgeColor : Colors.Transparent;
}

public sealed class LeaguePlayerViewModel
{
    public int Rank { get; init; }
    public string DisplayName { get; init; } = string.Empty;
    public string Initial => string.IsNullOrWhiteSpace(DisplayName) ? "V" : DisplayName.Trim()[0].ToString().ToUpperInvariant();
    public int WeeklyXp { get; init; }
    public int CurrentStreak { get; init; }
    public bool IsCurrentUser { get; init; }
    public bool IsTopThree => Rank <= 3;
    public bool IsNotTopThree => Rank > 3;
    public Color AvatarColor { get; init; } = Color.FromArgb("#1CB0F6");

    public Color MedalColor => Rank switch
    {
        1 => Color.FromArgb("#FFC800"),
        2 => Color.FromArgb("#B0BEC5"),
        3 => Color.FromArgb("#FF9600"),
        _ => Colors.Transparent
    };

    public Color RankNumberColor => Rank <= 5
        ? Color.FromArgb("#58CC02")
        : ThemeTokenHelper.GetColor("TextSecondaryLight", "TextSecondaryDark", Color.FromArgb("#777777"));

    public Color RowBackground => IsCurrentUser
        ? ThemeTokenHelper.GetColor("SecondarySoftLight", "SecondarySoftDark", Color.FromArgb("#DDF4FF"))
        : Colors.Transparent;

    public Color RowBorder => IsCurrentUser
        ? Color.FromArgb("#1CB0F6")
        : Colors.Transparent;

    public Color NameColor => IsCurrentUser
        ? ThemeTokenHelper.GetColor("SecondaryTextLight", "SecondaryTextDark", Color.FromArgb("#06658D"))
        : ThemeTokenHelper.GetColor("TextPrimaryLight", "TextPrimaryDark", Color.FromArgb("#4B4B4B"));
}

public sealed partial class LeaderboardViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ITokenStorageService _tokenStorage;

    private static readonly Color[] AvatarPalette =
    [
        Color.FromArgb("#1CB0F6"),
        Color.FromArgb("#CE82FF"),
        Color.FromArgb("#FF9600"),
        Color.FromArgb("#58CC02"),
        Color.FromArgb("#FF4B4B")
    ];

    public ObservableCollection<LeagueTierViewModel> Tiers { get; } = new();
    public ObservableCollection<LeaguePlayerViewModel> Players { get; } = new();

    [ObservableProperty]
    private string _currentLeagueName = "Giải Đồng";

    [ObservableProperty]
    private string _leagueSubtitle = "Giữ vững Top 3 để thăng hạng tuần này!";

    [ObservableProperty]
    private string _remainingDaysText = "Còn 3 ngày";

    [ObservableProperty]
    private bool _isRefreshing;

    public LeaderboardViewModel(
        IApiClient apiClient,
        ILocalLearningRepository learningRepository,
        ITokenStorageService tokenStorage)
    {
        _apiClient = apiClient;
        _learningRepository = learningRepository;
        _tokenStorage = tokenStorage;
        Title = "Bảng xếp hạng";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            var localStats = await _learningRepository.GetProfileStatsAsync();
            var cachedUser = await _tokenStorage.GetCachedUserAsync();
            string myName = cachedUser?.DisplayName ?? "Bạn";

            int daysUntilSunday = ((int)DayOfWeek.Sunday - (int)DateTime.Today.DayOfWeek + 7) % 7;
            RemainingDaysText = daysUntilSunday == 0 ? "Kết thúc hôm nay" : $"Còn {daysUntilSunday} ngày";

            int myWeeklyXp = localStats.TotalXp;
            var entries = new List<(string Name, int Xp, int Streak, bool IsMe)>();

            var online = await _apiClient.GetWeeklyLeaderboardAsync();
            if (online.IsSuccess && online.Value is not null && online.Value.TopEntries.Count > 0)
            {
                foreach (var e in online.Value.TopEntries)
                {
                    entries.Add((e.IsCurrentUser ? $"{e.DisplayName} (Bạn)" : e.DisplayName, e.WeeklyXp, e.CurrentStreak, e.IsCurrentUser));
                    if (e.IsCurrentUser) myWeeklyXp = e.WeeklyXp;
                }
            }

            if (!entries.Any(e => e.IsMe))
            {
                entries.Add(($"{myName} (Bạn)", myWeeklyXp, localStats.CurrentStreak, true));
            }

            // Xác định giải đấu hiện tại dựa theo XP tuần (giống Duolingo Leagues)
            var tierDefs = new (string Name, int MinXp, string ColorHex)[]
            {
                ("Giải Đồng", 0, "#CD7F32"),
                ("Giải Bạc", 50, "#90A4AE"),
                ("Giải Vàng", 150, "#FFC800"),
                ("Giải Ngọc Bích", 300, "#1CB0F6"),
                ("Giải Hồng Ngọc", 500, "#FF4B4B")
            };

            int activeTierIdx = 0;
            for (int i = 0; i < tierDefs.Length; i++)
            {
                if (myWeeklyXp >= tierDefs[i].MinXp) activeTierIdx = i;
            }

            CurrentLeagueName = tierDefs[activeTierIdx].Name;
            LeagueSubtitle = activeTierIdx < tierDefs.Length - 1
                ? $"Giữ vững Top 3 để thăng hạng lên {tierDefs[activeTierIdx + 1].Name}!"
                : "Bạn đang ở giải đấu cao nhất! Giữ vững vị trí #1 nhé!";

            Tiers.Clear();
            for (int i = 0; i < tierDefs.Length; i++)
            {
                Tiers.Add(new LeagueTierViewModel
                {
                    TierIndex = i,
                    Name = tierDefs[i].Name,
                    MinXp = tierDefs[i].MinXp,
                    BadgeColor = Color.FromArgb(tierDefs[i].ColorHex),
                    IsCurrent = i == activeTierIdx,
                    IsUnlocked = i <= activeTierIdx
                });
            }

            var sorted = entries.OrderByDescending(e => e.Xp).ToList();
            Players.Clear();
            for (int i = 0; i < sorted.Count; i++)
            {
                var p = sorted[i];
                Players.Add(new LeaguePlayerViewModel
                {
                    Rank = i + 1,
                    DisplayName = p.Name,
                    WeeklyXp = p.Xp,
                    CurrentStreak = p.Streak,
                    IsCurrentUser = p.IsMe,
                    AvatarColor = AvatarPalette[i % AvatarPalette.Length]
                });
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Không thể tải bảng xếp hạng: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            IsRefreshing = false;
        }
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }
}
