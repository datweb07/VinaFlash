using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class GiftInboxRowViewModel
{
    public GiftInboxItemDto Model { get; }
    public Guid GiftId => Model.GiftId;
    public string HeaderText => $"🎁 {Model.GiftName} từ {Model.SenderDisplayName}";
    public string MessageText => Model.MessageText;
    public string RewardLabel => Model.RewardKind switch
    {
        GiftRewardKind.Coins => $"+{Model.RewardAmount} Xu học tập",
        GiftRewardKind.XpBoost => $"+{Model.RewardAmount} Tăng tốc XP (15 phút)",
        GiftRewardKind.StreakFreeze => $"+{Model.RewardAmount} Khiên bảo vệ chuỗi",
        _ => "Quà tặng bạn bè"
    };
    public bool CanOpen => Model.Status == GiftStatus.Pending;
    public string StatusLabel => Model.Status switch
    {
        GiftStatus.Opened => "Đã mở quà ✓",
        GiftStatus.Expired => "Đã hết hạn",
        _ => "Đang chờ mở"
    };

    public GiftInboxRowViewModel(GiftInboxItemDto model) => Model = model;
}

public sealed class GiftCatalogRowViewModel
{
    public GiftCatalogItemDto Model { get; }
    public string GiftCode => Model.GiftCode;
    public string Name => Model.Name;
    public string Description => Model.Description;
    public string PriceLabel => Model.OwnedInInventory > 0
        ? $"Đang có {Model.OwnedInInventory} trong túi đồ (Gửi miễn phí)"
        : $"Giá gửi: {Model.CostCoins} Xu";

    public GiftCatalogRowViewModel(GiftCatalogItemDto model) => Model = model;
}

public sealed class FriendStreakRowViewModel
{
    public FriendStreakDto Model { get; }
    public Guid FriendUserId => Model.FriendUserId;
    public string FriendName => Model.FriendDisplayName;
    public string UsernameText => $"@{Model.FriendUsername}";
    public string StreakBadgeText => Model.EffectiveStreak > 0 ? $"🔥 {Model.EffectiveStreak} ngày" : "0 ngày";
    public string LongestText => $"Kỷ lục: {Model.LongestStreak} ngày";
    public string StatusMessage => Model.StatusMessage;
    public bool CanNudge => Model.CanNudgeNow;

    public FriendStreakRowViewModel(FriendStreakDto model) => Model = model;
}

public sealed class FriendsQuestRowViewModel
{
    public FriendsQuestDto Model { get; }
    public Guid QuestId => Model.QuestId;
    public string Title => Model.Title;
    public string PartnerText => $"Cùng với {Model.PartnerDisplayName} (@{Model.PartnerUsername})";
    public string ContributionText => $"Bạn: {Model.MyXp} XP • {Model.PartnerDisplayName}: {Model.PartnerXp} XP ({Model.CombinedXp}/{Model.TargetXp} XP)";
    public double ProgressRatio => Model.TargetXp <= 0 ? 0 : Math.Clamp((double)Model.CombinedXp / Model.TargetXp, 0, 1);
    public string RewardText => $"Thưởng mỗi người: +{Model.RewardCoins} Xu • +{Model.RewardGems} 💎";
    public bool CanClaim => Model.IsCompleted && !Model.IsClaimed;
    public string StatusLabel => Model.IsClaimed
        ? "Đã nhận thưởng ✓"
        : (Model.IsCompleted ? "Hoàn thành! Bấm nhận thưởng" : "Đang thực hiện");

    public FriendsQuestRowViewModel(FriendsQuestDto model) => Model = model;
}

[QueryProperty(nameof(InitialTab), "tab")]
[QueryProperty(nameof(PreselectedReceiverId), "receiverId")]
[QueryProperty(nameof(PreselectedReceiverName), "receiverName")]
public partial class FriendEngagementViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly IRewardQueue _rewardQueue;
    private readonly IVfDialogService _dialogService;

    [ObservableProperty]
    private string _activeTab = "Inbox";

    [ObservableProperty]
    private string _initialTab = string.Empty;

    [ObservableProperty]
    private string _preselectedReceiverId = string.Empty;

    [ObservableProperty]
    private string _preselectedReceiverName = string.Empty;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private FriendSummaryDto? _selectedRecipient;

    [ObservableProperty]
    private string _selectedPresetMessageCode = "msg_keep_going";

    public ObservableCollection<GiftInboxRowViewModel> Inbox { get; } = new();
    public ObservableCollection<GiftCatalogRowViewModel> GiftCatalog { get; } = new();
    public ObservableCollection<FriendSummaryDto> Friends { get; } = new();
    public ObservableCollection<FriendStreakRowViewModel> Streaks { get; } = new();
    public ObservableCollection<FriendsQuestRowViewModel> Quests { get; } = new();

    public bool IsInboxTab => ActiveTab == "Inbox";
    public bool IsSendTab => ActiveTab == "Send";
    public bool IsStreaksTab => ActiveTab == "Streaks";
    public bool IsQuestsTab => ActiveTab == "Quests";

    public ComponentTone InboxTabTone => IsInboxTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone SendTabTone => IsSendTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone StreaksTabTone => IsStreaksTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone QuestsTabTone => IsQuestsTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public ComponentTone MsgKeepGoingTone => SelectedPresetMessageCode == "msg_keep_going" ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone MsgCongratsTone => SelectedPresetMessageCode == "msg_congrats" ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone MsgGoodLuckTone => SelectedPresetMessageCode == "msg_good_luck" ? ComponentTone.Accent : ComponentTone.Neutral;

    public string SelectedRecipientLabel => SelectedRecipient is not null
        ? $"Người nhận: {SelectedRecipient.DisplayName} (@{SelectedRecipient.Username})"
        : (!string.IsNullOrWhiteSpace(PreselectedReceiverName)
            ? $"Người nhận: {Uri.UnescapeDataString(PreselectedReceiverName)}"
            : "Chọn một người bạn bên dưới để gửi quà");

    public bool HasNoInbox => !IsBusy && Inbox.Count == 0;
    public bool HasNoFriends => !IsBusy && Friends.Count == 0;
    public bool HasNoStreaks => !IsBusy && Streaks.Count == 0;
    public bool HasNoQuests => !IsBusy && Quests.Count == 0;

    public FriendEngagementViewModel(
        IApiClient apiClient,
        ILocalWalletRepository walletRepository,
        IRewardQueue rewardQueue,
        IVfDialogService dialogService)
    {
        _apiClient = apiClient;
        _walletRepository = walletRepository;
        _rewardQueue = rewardQueue;
        _dialogService = dialogService;
        Title = "Quà & Chuỗi bạn bè";
    }

    partial void OnInitialTabChanged(string value)
    {
        if (value is "Inbox" or "Send" or "Streaks" or "Quests")
        {
            ActiveTab = value;
        }
    }

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsInboxTab));
        OnPropertyChanged(nameof(IsSendTab));
        OnPropertyChanged(nameof(IsStreaksTab));
        OnPropertyChanged(nameof(IsQuestsTab));
        OnPropertyChanged(nameof(InboxTabTone));
        OnPropertyChanged(nameof(SendTabTone));
        OnPropertyChanged(nameof(StreaksTabTone));
        OnPropertyChanged(nameof(QuestsTabTone));
    }

    partial void OnSelectedRecipientChanged(FriendSummaryDto? value) =>
        OnPropertyChanged(nameof(SelectedRecipientLabel));

    partial void OnSelectedPresetMessageCodeChanged(string value)
    {
        OnPropertyChanged(nameof(MsgKeepGoingTone));
        OnPropertyChanged(nameof(MsgCongratsTone));
        OnPropertyChanged(nameof(MsgGoodLuckTone));
    }

    [RelayCommand]
    private void SelectTab(string tab) => ActiveTab = tab;

    [RelayCommand]
    private void SelectPresetMessage(string code) => SelectedPresetMessageCode = code;

    [RelayCommand]
    private void SelectRecipient(FriendSummaryDto? friend)
    {
        if (friend is not null) SelectedRecipient = friend;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var inboxTask = _apiClient.GetGiftInboxAsync();
            var catalogTask = _apiClient.GetGiftCatalogAsync();
            var friendsTask = _apiClient.GetFriendsAsync();
            var streaksTask = _apiClient.GetFriendStreaksAsync();
            var questsTask = _apiClient.GetActiveFriendsQuestsAsync();

            await Task.WhenAll(inboxTask, catalogTask, friendsTask, streaksTask, questsTask);

            if (!inboxTask.Result.IsSuccess)
            {
                ErrorMessage = inboxTask.Result.ErrorCode switch
                {
                    "NOT_AUTHENTICATED" => "Vui lòng đăng nhập để dùng Quà tặng & Chuỗi bạn bè.",
                    "NETWORK_ERROR" => "Không có kết nối mạng. Tính năng này cần kết nối máy chủ.",
                    _ => inboxTask.Result.ErrorMessage ?? "Không tải được dữ liệu."
                };
                return;
            }

            Inbox.Clear();
            foreach (var g in inboxTask.Result.Value ?? Array.Empty<GiftInboxItemDto>())
                Inbox.Add(new GiftInboxRowViewModel(g));

            GiftCatalog.Clear();
            foreach (var c in catalogTask.Result.Value ?? Array.Empty<GiftCatalogItemDto>())
                GiftCatalog.Add(new GiftCatalogRowViewModel(c));

            Friends.Clear();
            foreach (var f in friendsTask.Result.Value ?? Array.Empty<FriendSummaryDto>())
                Friends.Add(f);

            if (SelectedRecipient is null && Guid.TryParse(PreselectedReceiverId, out var preId))
            {
                SelectedRecipient = Friends.FirstOrDefault(f => f.UserId == preId);
            }
            else if (SelectedRecipient is null && Friends.Count > 0)
            {
                SelectedRecipient = Friends[0];
            }

            Streaks.Clear();
            foreach (var s in streaksTask.Result.Value ?? Array.Empty<FriendStreakDto>())
                Streaks.Add(new FriendStreakRowViewModel(s));

            Quests.Clear();
            foreach (var q in questsTask.Result.Value ?? Array.Empty<FriendsQuestDto>())
                Quests.Add(new FriendsQuestRowViewModel(q));
        }
        finally
        {
            IsBusy = false;
            RefreshEmptyFlags();
        }
    }

    [RelayCommand]
    private async Task OpenGiftAsync(GiftInboxRowViewModel? item)
    {
        if (item is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.OpenGiftAsync(item.GiftId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể mở hộp quà.";
            return;
        }

        await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

        if (!res.Value.IsAlreadyOpened)
        {
            string rewardSub = res.Value.RewardKind switch
            {
                GiftRewardKind.Coins => $"Bạn vừa nhận +{res.Value.RewardAmount} Xu từ {item.Model.SenderDisplayName}!",
                GiftRewardKind.XpBoost => $"Bạn vừa nhận +{res.Value.RewardAmount} Tăng tốc XP từ {item.Model.SenderDisplayName}!",
                _ => $"Bạn vừa mở quà từ {item.Model.SenderDisplayName}!"
            };

            await _rewardQueue.EnqueueAsync(RewardEvent.GiftReceived(
                title: res.Value.GiftName,
                subtitle: rewardSub,
                itemCode: item.Model.GiftCode,
                quantity: res.Value.RewardAmount));
        }

        StatusMessage = $"Đã mở {res.Value.GiftName}!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task SendGiftAsync(GiftCatalogRowViewModel? gift)
    {
        if (gift is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        Guid receiverId = SelectedRecipient?.UserId
            ?? (Guid.TryParse(PreselectedReceiverId, out var parsed) ? parsed : Guid.Empty);
        string receiverName = SelectedRecipient?.DisplayName
            ?? (!string.IsNullOrWhiteSpace(PreselectedReceiverName) ? Uri.UnescapeDataString(PreselectedReceiverName) : "bạn của bạn");

        if (receiverId == Guid.Empty)
        {
            ErrorMessage = "Vui lòng chọn một người bạn để gửi quà.";
            return;
        }

        string costSummary = gift.Model.OwnedInInventory > 0
            ? "Sử dụng 1 món quà đang có trong túi đồ."
            : $"Trừ {gift.Model.CostCoins} Xu từ ví của bạn.";

        bool confirm = await _dialogService.ConfirmAsync(
            "Xác nhận tặng quà",
            $"Gửi \"{gift.Name}\" tới {receiverName}?\n{costSummary}",
            confirmText: "Gửi quà",
            cancelText: "Hủy");
        if (!confirm) return;

        var req = new SendGiftRequest(
            ReceiverUserId: receiverId,
            GiftCode: gift.GiftCode,
            PresetMessageCode: SelectedPresetMessageCode,
            IdempotencyKey: $"mobile_gift_{Guid.NewGuid():N}",
            UseInventoryIfAvailable: true);

        var res = await _apiClient.SendGiftAsync(req);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể gửi quà.";
            return;
        }

        var walletRes = await _apiClient.GetWalletAsync();
        if (walletRes.IsSuccess && walletRes.Value is not null)
        {
            await _walletRepository.SaveSnapshotAsync(walletRes.Value);
        }

        StatusMessage = $"Đã gửi \"{gift.Name}\" tới {receiverName}! 🎁";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task NudgeFriendAsync(FriendStreakRowViewModel? item)
    {
        if (item is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.NudgeFriendAsync(item.FriendUserId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể gửi lời nhắc.";
            return;
        }

        StatusMessage = res.Value.Message;
        await LoadAsync();
    }

    [RelayCommand]
    private async Task StartQuestWithFriendAsync(FriendSummaryDto? friend)
    {
        if (friend is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.StartWeeklyFriendsQuestAsync(friend.UserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể bắt đầu nhiệm vụ tuần.";
            return;
        }

        StatusMessage = $"Đã bắt đầu nhiệm vụ tuần cùng {friend.DisplayName}!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ClaimQuestAsync(FriendsQuestRowViewModel? item)
    {
        if (item is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.ClaimFriendsQuestAsync(item.QuestId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng nhiệm vụ.";
            return;
        }

        await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

        if (!res.Value.IsAlreadyClaimed)
        {
            await _rewardQueue.EnqueueAsync(RewardEvent.GiftReceived(
                title: "Hoàn thành Friends Quest!",
                subtitle: $"+{res.Value.CoinsAwarded} Xu & +{res.Value.GemsAwarded} Kim cương cùng {item.Model.PartnerDisplayName}!",
                itemCode: "friends_quest",
                quantity: res.Value.CoinsAwarded));
        }

        StatusMessage = $"Đã nhận thưởng Friends Quest (+{res.Value.CoinsAwarded} Xu, +{res.Value.GemsAwarded} 💎)!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");

    private void RefreshEmptyFlags()
    {
        OnPropertyChanged(nameof(HasNoInbox));
        OnPropertyChanged(nameof(HasNoFriends));
        OnPropertyChanged(nameof(HasNoStreaks));
        OnPropertyChanged(nameof(HasNoQuests));
        OnPropertyChanged(nameof(SelectedRecipientLabel));
    }
}
