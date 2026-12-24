using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed class LeagueTierViewModel
{
    public int TierIndex { get; init; }
    public string Name { get; init; } = string.Empty;
    public Color BadgeColor { get; init; } = Colors.Transparent;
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
    public string Username { get; init; } = string.Empty;
    public string Initial => string.IsNullOrWhiteSpace(DisplayName) ? "V" : DisplayName.Trim()[0].ToString().ToUpperInvariant();
    public int WeeklyXp { get; init; }
    public string SubtitleText { get; init; } = string.Empty;
    public string Zone { get; init; } = "Safe";
    public bool IsCurrentUser { get; init; }
    public bool IsTopThree => Rank is >= 1 and <= 3;
    public bool IsNotTopThree => !IsTopThree;
    public string RankLabel => Rank > 0 ? Rank.ToString() : "-";
    public Color AvatarColor { get; init; } = ThemeTokenHelper.Get("SecondaryLight");

    public Color MedalColor => Rank switch
    {
        1 => ThemeTokenHelper.Get("TierGold"),
        2 => ThemeTokenHelper.Get("PodiumSilver"),
        3 => ThemeTokenHelper.Get("WarningLight"),
        _ => Colors.Transparent
    };

    public Color RankNumberColor => Zone switch
    {
        "Promotion" => ThemeTokenHelper.Get("PrimaryLight"),
        "Demotion" => ThemeTokenHelper.Get("ErrorLight"),
        _ => ThemeTokenHelper.Themed("TextSecondary")
    };

    public Color RowBackground => IsCurrentUser
        ? ThemeTokenHelper.Themed("SecondarySoft")
        : Colors.Transparent;

    public Color RowBorder => IsCurrentUser
        ? ThemeTokenHelper.Get("SecondaryLight")
        : Colors.Transparent;

    public Color NameColor => IsCurrentUser
        ? ThemeTokenHelper.Themed("SecondaryText")
        : ThemeTokenHelper.Themed("TextPrimary");
}

public sealed partial class LeaderboardViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IRewardQueue _rewardQueue;

    // Đọc token lúc dùng (không phải lúc nạp lớp) để luôn có sẵn ResourceDictionary
    private static Color[] AvatarPalette =>
    [
        ThemeTokenHelper.Get("SecondaryLight"),
        ThemeTokenHelper.Get("AchievementLight"),
        ThemeTokenHelper.Get("WarningLight"),
        ThemeTokenHelper.Get("PrimaryLight"),
        ThemeTokenHelper.Get("ErrorLight")
    ];

    public ObservableCollection<LeagueTierViewModel> Tiers { get; } = new();
    public ObservableCollection<LeaguePlayerViewModel> Players { get; } = new();

    [ObservableProperty]
    private LeaderboardScope _activeScope = LeaderboardScope.League;

    [ObservableProperty]
    private string _currentLeagueName = "Hạng Đồng";

    [ObservableProperty]
    private string _leagueSubtitle = "Giải đấu tuần 30 người - giữ vững nhóm đầu để thăng hạng!";

    [ObservableProperty]
    private string _remainingDaysText = "Còn 3 ngày";

    [ObservableProperty]
    private string _zoneHintText = "NHÓM THĂNG HẠNG";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private PendingLeagueRewardDto? _pendingReward;

    [ObservableProperty]
    private bool _isRefreshing;

    public bool IsLeagueScope => ActiveScope == LeaderboardScope.League;
    public bool HasPendingReward => PendingReward is not null;
    public bool IsEmpty => !IsBusy && Players.Count == 0;

    public ComponentTone LeagueTabTone => ActiveScope == LeaderboardScope.League ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone FriendsTabTone => ActiveScope == LeaderboardScope.Friends ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone MonthlyTabTone => ActiveScope == LeaderboardScope.Monthly ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone AllTimeTabTone => ActiveScope == LeaderboardScope.AllTime ? ComponentTone.Accent : ComponentTone.Neutral;

    public string PendingRewardTitle => PendingReward is null
        ? string.Empty
        : PendingReward.Outcome == LeagueOutcome.Promoted
            ? $"🎉 Chúc mừng lên {LeagueRulesEngine.GetTierNameVi(PendingReward.NextTier)}!"
            : $"🏆 Kết quả giải đấu tuần {PendingReward.WeekKey}";

    public string PendingRewardSubtitle => PendingReward is null
        ? string.Empty
        : $"Hạng #{PendingReward.FinalRank} • Thưởng: +{PendingReward.RewardCoins} Xu, +{PendingReward.RewardGems} Kim cương 💎";

    public LeaderboardViewModel(
        IApiClient apiClient,
        ILocalLearningRepository learningRepository,
        ILocalWalletRepository walletRepository,
        ITokenStorageService tokenStorage,
        IRewardQueue rewardQueue)
    {
        _apiClient = apiClient;
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _tokenStorage = tokenStorage;
        _rewardQueue = rewardQueue;
        Title = "Bảng xếp hạng";
    }

    partial void OnActiveScopeChanged(LeaderboardScope value)
    {
        OnPropertyChanged(nameof(IsLeagueScope));
        OnPropertyChanged(nameof(LeagueTabTone));
        OnPropertyChanged(nameof(FriendsTabTone));
        OnPropertyChanged(nameof(MonthlyTabTone));
        OnPropertyChanged(nameof(AllTimeTabTone));
    }

    partial void OnPendingRewardChanged(PendingLeagueRewardDto? value)
    {
        OnPropertyChanged(nameof(HasPendingReward));
        OnPropertyChanged(nameof(PendingRewardTitle));
        OnPropertyChanged(nameof(PendingRewardSubtitle));
    }

    [RelayCommand]
    private async Task SelectScopeAsync(string scopeName)
    {
        if (Enum.TryParse<LeaderboardScope>(scopeName, out var parsed) && parsed != ActiveScope)
        {
            ActiveScope = parsed;
            await LoadAsync();
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;

        try
        {
            if (ActiveScope == LeaderboardScope.League)
            {
                await LoadLeague2Async();
            }
            else
            {
                await LoadScopedBoardAsync(ActiveScope);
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
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    private async Task LoadLeague2Async()
    {
        var res = await _apiClient.GetMyLeagueOverviewAsync();
        if (res.IsSuccess && res.Value is not null)
        {
            var ov = res.Value;
            CurrentLeagueName = $"{ov.TierNameVi} • Bảng #{ov.GroupNumber}";
            PendingReward = ov.PendingReward;

            var remain = DateTime.SpecifyKind(ov.EndsAtUtc, DateTimeKind.Utc) - DateTime.UtcNow;
            RemainingDaysText = remain.TotalDays >= 1
                ? $"Còn {(int)remain.TotalDays} ngày"
                : remain.TotalHours >= 1 ? $"Còn {(int)remain.TotalHours} giờ" : "Sắp chốt tuần";

            LeagueSubtitle = ov.IsMyAccountDisqualified
                ? "Tài khoản đang tạm loại khỏi giải đấu tuần này do bất thường XP."
                : ov.PromotionCutoffRank > 0
                    ? $"Top {ov.PromotionCutoffRank} thăng hạng" + (ov.DemotionStartRank > 0 ? $" • Từ hạng #{ov.DemotionStartRank} giáng hạng" : "")
                    : "Hạng Kim cương cao nhất - bảo vệ vị trí dẫn đầu!";

            ZoneHintText = ov.PromotionCutoffRank > 0
                ? $"TOP {ov.PromotionCutoffRank} THĂNG HẠNG"
                : "BẢNG ĐẤU KIM CƯƠNG";

            PopulateTiers((int)ov.Tier);

            Players.Clear();
            for (int i = 0; i < ov.Standings.Count; i++)
            {
                var s = ov.Standings[i];
                string zoneLabel = s.Zone switch
                {
                    "Promotion" => "↑ Vùng thăng hạng",
                    "Demotion" => "↓ Nguy cơ giáng hạng",
                    "Disqualified" => "⛔ Tạm loại khỏi giải",
                    _ => "An toàn"
                };

                Players.Add(new LeaguePlayerViewModel
                {
                    Rank = s.Rank,
                    DisplayName = s.IsCurrentUser ? $"{s.DisplayName} (Bạn)" : s.DisplayName,
                    Username = s.Username,
                    WeeklyXp = s.WeeklyXp,
                    SubtitleText = $"@{s.Username} • {zoneLabel}",
                    Zone = s.Zone,
                    IsCurrentUser = s.IsCurrentUser,
                    AvatarColor = AvatarPalette[i % AvatarPalette.Length]
                });
            }
            return;
        }

        // Fallback ngoại tuyến
        var localStats = await _learningRepository.GetProfileStatsAsync();
        var cachedUser = await _tokenStorage.GetCachedUserAsync();
        CurrentLeagueName = "Hạng Đồng (Ngoại tuyến)";
        LeagueSubtitle = "Kết nối mạng để xem bảng đấu 30 người theo thời gian thực.";
        RemainingDaysText = "Offline";
        ZoneHintText = "CHẾ ĐỘ NGOẠI TUYẾN";
        PendingReward = null;
        PopulateTiers(0);

        Players.Clear();
        Players.Add(new LeaguePlayerViewModel
        {
            Rank = 1,
            DisplayName = $"{cachedUser?.DisplayName ?? "Bạn"} (Bạn)",
            WeeklyXp = localStats.TotalXp,
            SubtitleText = $"Chuỗi {localStats.CurrentStreak} ngày",
            Zone = "Safe",
            IsCurrentUser = true,
            AvatarColor = AvatarPalette[0]
        });
    }

    private async Task LoadScopedBoardAsync(LeaderboardScope scope)
    {
        PendingReward = null;
        var res = await _apiClient.GetScopedLeaderboardAsync(scope, limit: 50);
        if (!res.IsSuccess || res.Value is null)
        {
            Players.Clear();
            ErrorMessage = res.ErrorMessage ?? "Không tải được bảng xếp hạng này khi ngoại tuyến.";
            return;
        }

        CurrentLeagueName = scope switch
        {
            LeaderboardScope.Friends => "Bảng xếp hạng Bạn bè",
            LeaderboardScope.Monthly => $"BXH {res.Value.PeriodLabel}",
            _ => "BXH Tất cả thời gian"
        };
        LeagueSubtitle = res.Value.PeriodLabel;
        RemainingDaysText = scope == LeaderboardScope.Friends ? "Bạn bè" : "Tổng hợp";
        ZoneHintText = res.Value.PeriodLabel.ToUpperInvariant();

        Players.Clear();
        for (int i = 0; i < res.Value.Entries.Count; i++)
        {
            var e = res.Value.Entries[i];
            string streakText = e.CurrentStreak.HasValue ? $"🔥 {e.CurrentStreak.Value} ngày" : "Ẩn streak";
            Players.Add(new LeaguePlayerViewModel
            {
                Rank = e.Rank,
                DisplayName = e.IsCurrentUser ? $"{e.DisplayName} (Bạn)" : e.DisplayName,
                Username = e.Username,
                WeeklyXp = e.Xp,
                SubtitleText = $"@{e.Username} • {streakText}",
                Zone = e.Rank <= 3 ? "Promotion" : "Safe",
                IsCurrentUser = e.IsCurrentUser,
                AvatarColor = AvatarPalette[i % AvatarPalette.Length]
            });
        }
    }

    [RelayCommand]
    private async Task ClaimPendingRewardAsync()
    {
        if (PendingReward is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.ClaimLeagueRewardAsync(PendingReward.LeagueMemberId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng giải đấu.";
            return;
        }

        await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

        if (!res.Value.IsAlreadyClaimed)
        {
            string title = res.Value.Outcome == LeagueOutcome.Promoted
                ? $"Thăng lên {LeagueRulesEngine.GetTierNameVi(res.Value.NextTier)}!"
                : $"Hoàn thành giải đấu tuần {res.Value.WeekKey}";

            await _rewardQueue.EnqueueAsync(new RewardEvent
            {
                Type = RewardEventType.LeagueChanged,
                Title = title,
                Subtitle = $"Hạng #{res.Value.FinalRank} • +{res.Value.CoinsAwarded} Xu & +{res.Value.GemsAwarded} Kim cương 💎",
                Amount = Math.Max(res.Value.CoinsAwarded, res.Value.GemsAwarded),
                IconKey = "league_trophy",
                Priority = RewardEvent.GetDefaultPriority(RewardEventType.LeagueChanged)
            });
        }

        PendingReward = null;
        StatusMessage = $"Đã nhận thưởng giải đấu tuần (+{res.Value.CoinsAwarded} Xu, +{res.Value.GemsAwarded} 💎)!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task OpenPlayerProfileAsync(LeaguePlayerViewModel? player)
    {
        if (player is null || string.IsNullOrWhiteSpace(player.Username)) return;
        await Shell.Current.GoToAsync($"public-profile?username={Uri.EscapeDataString(player.Username)}");
    }

    private void PopulateTiers(int activeTierIdx)
    {
        var tierDefs = new (string Name, string ColorKey)[]
        {
            ("Hạng Đồng", "TierBronze"),
            ("Hạng Bạc", "TierSilver"),
            ("Hạng Vàng", "TierGold"),
            ("Hạng Bạch kim", "TierPlatinum"),
            ("Hạng Kim cương", "TierDiamond")
        };

        Tiers.Clear();
        for (int i = 0; i < tierDefs.Length; i++)
        {
            Tiers.Add(new LeagueTierViewModel
            {
                TierIndex = i,
                Name = tierDefs[i].Name,
                BadgeColor = ThemeTokenHelper.Get(tierDefs[i].ColorKey),
                IsCurrent = i == activeTierIdx,
                IsUnlocked = i <= activeTierIdx
            });
        }
    }

    [RelayCommand]
    private async Task OpenProfileAsync()
    {
        await Shell.Current.GoToAsync("profile");
    }
}
