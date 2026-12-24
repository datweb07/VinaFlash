using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Quests;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;

namespace VinaFlash.Mobile.ViewModels;

public sealed class QuestCardItem
{
    public QuestProgressDto Quest { get; }
    public Guid QuestId => Quest.QuestId;
    public string Title => Quest.Title;
    public string Description => Quest.Description;
    public string PeriodBadge => Quest.Period switch
    {
        QuestPeriod.Daily => "HẰNG NGÀY",
        QuestPeriod.Weekly => "HẰNG TUẦN",
        QuestPeriod.Monthly => "HẰNG THÁNG",
        _ => "NHIỆM VỤ"
    };
    public string ProgressText => $"{Quest.CurrentValue} / {Quest.TargetValue}";
    public double ProgressRatio => Quest.TargetValue > 0
        ? Math.Clamp((double)Quest.CurrentValue / Quest.TargetValue, 0.0, 1.0)
        : 0.0;
    public string RewardText
    {
        get
        {
            var parts = new List<string>();
            if (Quest.RewardCoins > 0) parts.Add($"+{Quest.RewardCoins} Xu");
            if (Quest.RewardGems > 0) parts.Add($"+{Quest.RewardGems} Kim cương");
            return parts.Count > 0 ? string.Join(" • ", parts) : "Phần thưởng đặc biệt";
        }
    }
    public bool CanClaim => Quest.CanClaim;
    public string StatusLabel => Quest.IsClaimed
        ? "Đã nhận thưởng"
        : (Quest.IsCompleted ? "Sẵn sàng nhận thưởng!" : "Đang tiến hành");

    public QuestCardItem(QuestProgressDto quest) => Quest = quest;
}

public sealed class Achievement2CardItem
{
    public Achievement2Dto Data { get; }
    public Guid Id => Data.Id;
    public string Title => Data.Title;
    public string Description => Data.Description;
    public bool IsUnlocked => Data.IsUnlocked;
    public bool CanClaim => Data.CanClaim;

    public string KindAndRarityLabel
    {
        get
        {
            string kind = Data.Kind == AchievementKind.Medal ? "HUÂN CHƯƠNG" : "HUY HIỆU";
            string rarity = Data.Rarity switch
            {
                RewardRarity.Epic => "SỬ THI",
                RewardRarity.Rare => "HIẾM",
                _ => "PHỔ THÔNG"
            };
            return $"{kind} • {rarity}";
        }
    }

    public string TierLabel => Data.AchievedTier switch
    {
        MedalTier.Diamond => "Bậc Kim Cương",
        MedalTier.Gold => "Bậc Vàng",
        MedalTier.Silver => "Bậc Bạc",
        MedalTier.Bronze => Data.Kind == AchievementKind.Medal ? "Bậc Đồng" : "Đã mở khóa",
        _ => "Chưa mở khóa"
    };

    public string ProgressText => $"{Math.Min(Data.CurrentValue, Data.NextThreshold)} / {Data.NextThreshold}";
    public double ProgressRatio => Data.NextThreshold > 0
        ? Math.Clamp((double)Data.CurrentValue / Data.NextThreshold, 0.0, 1.0)
        : 0.0;

    public string RewardText
    {
        get
        {
            var parts = new List<string>();
            if (Data.RewardCoins > 0) parts.Add($"+{Data.RewardCoins} Xu");
            if (Data.RewardGems > 0) parts.Add($"+{Data.RewardGems} Kim cương");
            return parts.Count > 0 ? string.Join(" • ", parts) : "+5 Kim cương";
        }
    }

    public string UnlockedDateText => Data.UnlockedAtUtc.HasValue
        ? $"Đạt ngày {Data.UnlockedAtUtc.Value.ToLocalTime():dd/MM/yyyy}"
        : string.Empty;

    public Color TierBadgeBg => Data.AchievedTier switch
    {
        MedalTier.Diamond => ThemeTokenHelper.Get("MedalDiamondBg"),
        MedalTier.Gold => ThemeTokenHelper.Get("MedalGoldBg"),
        MedalTier.Silver => ThemeTokenHelper.Get("MedalSilverBg"),
        MedalTier.Bronze => ThemeTokenHelper.Get("MedalBronzeBg"),
        _ => ThemeTokenHelper.Get("MedalNoneBg")
    };

    public Color TierBadgeText => Data.AchievedTier switch
    {
        MedalTier.Diamond => ThemeTokenHelper.Get("MedalDiamondText"),
        MedalTier.Gold => ThemeTokenHelper.Get("MedalGoldText"),
        MedalTier.Silver => ThemeTokenHelper.Get("MedalSilverText"),
        MedalTier.Bronze => ThemeTokenHelper.Get("MedalBronzeText"),
        _ => ThemeTokenHelper.Get("MedalNoneText")
    };

    public Achievement2CardItem(Achievement2Dto data) => Data = data;
}

public sealed partial class TrophyAndQuestsViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IRewardQueue _rewardQueue;

    [ObservableProperty]
    private bool _isQuestsTab = true;

    [ObservableProperty]
    private bool _isOfflineOrGuest;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private Achievement2CardItem? _selectedAchievementForShare;

    public bool IsTrophyTab => !IsQuestsTab;
    public bool HasSelectedShareCard => SelectedAchievementForShare is not null;
    public ComponentTone QuestsTabTone => IsQuestsTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone TrophyTabTone => !IsQuestsTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public ObservableCollection<QuestCardItem> Quests { get; } = new();
    public ObservableCollection<Achievement2CardItem> Achievements { get; } = new();

    public TrophyAndQuestsViewModel(
        IApiClient apiClient,
        ILocalWalletRepository walletRepository,
        ITokenStorageService tokenStorage,
        IRewardQueue rewardQueue)
    {
        _apiClient = apiClient;
        _walletRepository = walletRepository;
        _tokenStorage = tokenStorage;
        _rewardQueue = rewardQueue;
        Title = "Tủ Huy hiệu & Nhiệm vụ";
    }

    partial void OnIsQuestsTabChanged(bool value)
    {
        OnPropertyChanged(nameof(IsTrophyTab));
        OnPropertyChanged(nameof(QuestsTabTone));
        OnPropertyChanged(nameof(TrophyTabTone));
    }

    partial void OnSelectedAchievementForShareChanged(Achievement2CardItem? value)
        => OnPropertyChanged(nameof(HasSelectedShareCard));

    [RelayCommand]
    private void SelectQuestsTab() => IsQuestsTab = true;

    [RelayCommand]
    private void SelectTrophyTab() => IsQuestsTab = false;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        StatusMessage = string.Empty;
        IsOfflineOrGuest = false;

        try
        {
            var token = await _tokenStorage.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                IsOfflineOrGuest = true;
                StatusMessage = "Hãy đăng nhập ở tab Hồ sơ để đồng bộ Nhiệm vụ Ngày/Tuần/Tháng và Tủ Huy hiệu 2.0.";
                Quests.Clear();
                Achievements.Clear();
                return;
            }

            var questsTask = _apiClient.GetQuestsAsync();
            var achsTask = _apiClient.GetAchievementsV2Async();
            await Task.WhenAll(questsTask, achsTask);

            if (!questsTask.Result.IsSuccess || !achsTask.Result.IsSuccess)
            {
                ErrorMessage = questsTask.Result.ErrorMessage ?? achsTask.Result.ErrorMessage ?? "Không thể tải dữ liệu.";
                return;
            }

            Quests.Clear();
            foreach (var q in questsTask.Result.Value ?? [])
            {
                Quests.Add(new QuestCardItem(q));
            }

            Achievements.Clear();
            foreach (var a in achsTask.Result.Value ?? [])
            {
                Achievements.Add(new Achievement2CardItem(a));
            }
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi tải Tủ Huy hiệu & Nhiệm vụ: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClaimQuestAsync(QuestCardItem? card)
    {
        if (card is null || !card.CanClaim || IsBusy) return;

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            var res = await _apiClient.ClaimQuestRewardAsync(card.QuestId);
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng nhiệm vụ.";
                return;
            }

            await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);
            await EnqueueClaimRewardsAsync(res.Value, isMedal: false);
            await LoadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ClaimAchievementAsync(Achievement2CardItem? card)
    {
        if (card is null || !card.CanClaim || IsBusy) return;

        IsBusy = true;
        ErrorMessage = null;

        try
        {
            var res = await _apiClient.ClaimAchievementRewardAsync(card.Id);
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng thành tích.";
                return;
            }

            await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);
            await EnqueueClaimRewardsAsync(res.Value, isMedal: card.Data.Kind == AchievementKind.Medal);
            await LoadAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void OpenSharePreview(Achievement2CardItem? card)
    {
        if (card is null || !card.IsUnlocked) return;
        SelectedAchievementForShare = card;
    }

    [RelayCommand]
    private void CloseSharePreview()
    {
        SelectedAchievementForShare = null;
    }

    [RelayCommand]
    private async Task OpenFriendQuestsAsync() => await Shell.Current.GoToAsync("friend-engagement");

    private async Task EnqueueClaimRewardsAsync(ClaimRewardResponseDto claim, bool isMedal)
    {
        if (claim.IsAlreadyClaimed) return;

        var rewards = new List<RewardEvent>();
        if (isMedal)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.MedalUnlocked,
                Title = claim.Title,
                Subtitle = claim.ClaimedTier.HasValue ? $"Đã nhận thưởng bậc {claim.ClaimedTier.Value}!" : "Đã nhận thưởng huân chương!",
                IconKey = "medal_star"
            });
        }

        if (claim.CoinsAwarded > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.CoinsReceived,
                Title = $"+{claim.CoinsAwarded} Xu",
                Subtitle = $"Thưởng {claim.Title}",
                Amount = claim.CoinsAwarded,
                IconKey = "coin",
                MergeKey = "claim_coins"
            });
        }

        if (claim.GemsAwarded > 0)
        {
            rewards.Add(new RewardEvent
            {
                Type = RewardEventType.GemsReceived,
                Title = $"+{claim.GemsAwarded} Kim cương",
                Subtitle = $"Thưởng {claim.Title}",
                Amount = claim.GemsAwarded,
                IconKey = "gem",
                MergeKey = "claim_gems"
            });
        }

        if (rewards.Count > 0)
        {
            await _rewardQueue.EnqueueRangeAsync(rewards);
        }
    }
}
