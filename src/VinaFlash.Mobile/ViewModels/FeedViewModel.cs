using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Avatar;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.ViewModels;

public partial class FeedItemViewModel : ObservableObject
{
    public FeedItemDto Model { get; }
    public IDrawable AvatarDrawable { get; }

    public Guid EventId => Model.EventId;
    public string ActorDisplayName => Model.ActorDisplayName;
    public string ActorUsername => Model.ActorUsername;
    public string ActorUsernameText => $"@{Model.ActorUsername}";
    public string HeadlineText => Model.HeadlineText;
    public string? DetailText => Model.DetailText;
    public bool HasDetail => !string.IsNullOrWhiteSpace(Model.DetailText);
    public bool CanSendGift => Model.CanSendGift;
    public string RelativeTimeText { get; }

    [ObservableProperty]
    private int _totalReactions;

    [ObservableProperty]
    private ReactionType? _myReaction;

    private Dictionary<ReactionType, int> _counts;

    public ComponentTone HeartTone => MyReaction == ReactionType.Heart ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone CelebrateTone => MyReaction == ReactionType.Celebrate ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone ClapTone => MyReaction == ReactionType.Clap ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone FireTone => MyReaction == ReactionType.Fire ? ComponentTone.Accent : ComponentTone.Neutral;

    public string HeartLabel => FormatReaction("❤️", ReactionType.Heart);
    public string CelebrateLabel => FormatReaction("🎉", ReactionType.Celebrate);
    public string ClapLabel => FormatReaction("👏", ReactionType.Clap);
    public string FireLabel => FormatReaction("🔥", ReactionType.Fire);

    public FeedItemViewModel(FeedItemDto model)
    {
        Model = model;
        AvatarDrawable = new AvatarCanvasDrawable { Config = model.ActorAvatar };
        RelativeTimeText = FormatRelativeTime(model.CreatedAtUtc);
        _totalReactions = model.TotalReactions;
        _myReaction = model.MyReaction;
        _counts = model.ReactionBreakdown.ToDictionary(x => x.Type, x => x.Count);
    }

    public void ApplyReactionUpdate(ToggleReactionResponse response)
    {
        TotalReactions = response.TotalReactions;
        MyReaction = response.MyReaction;
        _counts = response.ReactionBreakdown.ToDictionary(x => x.Type, x => x.Count);

        OnPropertyChanged(nameof(HeartTone));
        OnPropertyChanged(nameof(CelebrateTone));
        OnPropertyChanged(nameof(ClapTone));
        OnPropertyChanged(nameof(FireTone));
        OnPropertyChanged(nameof(HeartLabel));
        OnPropertyChanged(nameof(CelebrateLabel));
        OnPropertyChanged(nameof(ClapLabel));
        OnPropertyChanged(nameof(FireLabel));
    }

    private string FormatReaction(string emoji, ReactionType type)
    {
        int c = _counts.GetValueOrDefault(type, 0);
        return c > 0 ? $"{emoji} {c}" : emoji;
    }

    private static string FormatRelativeTime(DateTime createdAtUtc)
    {
        var utc = createdAtUtc.Kind == DateTimeKind.Local
            ? createdAtUtc.ToUniversalTime()
            : DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);

        var diff = DateTime.UtcNow - utc;
        if (diff.TotalSeconds < 60) return "Vừa xong";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes} phút trước";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours} giờ trước";
        if (diff.TotalDays < 7) return $"{(int)diff.TotalDays} ngày trước";
        return utc.ToLocalTime().ToString("dd/MM/yyyy");
    }
}

public partial class FeedViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly IHapticFeedbackService _haptic;
    private readonly IVfDialogService _dialogService;

    [ObservableProperty]
    private bool _isLoadingMore;

    [ObservableProperty]
    private bool _hasMore;

    [ObservableProperty]
    private string? _nextCursor;

    public ObservableCollection<FeedItemViewModel> Items { get; } = new();

    public bool IsEmpty => !IsBusy && !HasError && Items.Count == 0;

    public FeedViewModel(
        IApiClient apiClient,
        IHapticFeedbackService haptic,
        IVfDialogService dialogService)
    {
        _apiClient = apiClient;
        _haptic = haptic;
        _dialogService = dialogService;
        Title = "Cộng đồng";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            NextCursor = null;
            HasMore = false;

            var res = await _apiClient.GetFeedAsync(cursor: null, pageSize: 20);
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorCode switch
                {
                    "NOT_AUTHENTICATED" => "Vui lòng đăng nhập để xem hoạt động của bạn bè.",
                    "NETWORK_ERROR" => "Không có kết nối mạng. Bảng tin cộng đồng cần kết nối máy chủ.",
                    _ => res.ErrorMessage ?? "Không tải được bảng tin cộng đồng."
                };
                return;
            }

            Items.Clear();
            foreach (var item in res.Value.Items)
            {
                Items.Add(new FeedItemViewModel(item));
            }

            NextCursor = res.Value.NextCursor;
            HasMore = res.Value.HasMore;
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmpty));
        }
    }

    [RelayCommand]
    private async Task LoadMoreAsync()
    {
        if (IsBusy || IsLoadingMore || !HasMore || string.IsNullOrWhiteSpace(NextCursor)) return;

        try
        {
            IsLoadingMore = true;
            var res = await _apiClient.GetFeedAsync(cursor: NextCursor, pageSize: 20);
            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không tải thêm được hoạt động.";
                return;
            }

            foreach (var item in res.Value.Items)
            {
                Items.Add(new FeedItemViewModel(item));
            }

            NextCursor = res.Value.NextCursor;
            HasMore = res.Value.HasMore;
        }
        finally
        {
            IsLoadingMore = false;
        }
    }

    [RelayCommand]
    private Task ReactHeartAsync(FeedItemViewModel? item) => ToggleReactionAsync(item, ReactionType.Heart);

    [RelayCommand]
    private Task ReactCelebrateAsync(FeedItemViewModel? item) => ToggleReactionAsync(item, ReactionType.Celebrate);

    [RelayCommand]
    private Task ReactClapAsync(FeedItemViewModel? item) => ToggleReactionAsync(item, ReactionType.Clap);

    [RelayCommand]
    private Task ReactFireAsync(FeedItemViewModel? item) => ToggleReactionAsync(item, ReactionType.Fire);

    private async Task ToggleReactionAsync(FeedItemViewModel? item, ReactionType reaction)
    {
        if (item is null) return;

        _haptic.TriggerClick();
        var res = await _apiClient.ToggleFeedReactionAsync(item.EventId, reaction);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể gửi cảm xúc.";
            return;
        }

        item.ApplyReactionUpdate(res.Value);
    }

    [RelayCommand]
    private async Task OpenActorProfileAsync(FeedItemViewModel? item)
    {
        if (item is null || string.IsNullOrWhiteSpace(item.ActorUsername)) return;
        await Shell.Current.GoToAsync($"public-profile?username={Uri.EscapeDataString(item.ActorUsername)}");
    }

    [RelayCommand]
    private async Task OpenGiftAsync(FeedItemViewModel? item)
    {
        if (item is null) return;
        await Shell.Current.GoToAsync(
            $"friend-engagement?tab=Send&receiverId={item.Model.ActorUserId}&receiverName={Uri.EscapeDataString(item.ActorDisplayName)}");
    }

    [RelayCommand]
    private async Task OpenFriendsAsync() => await Shell.Current.GoToAsync("friends");

    [RelayCommand]
    private async Task OpenNotificationsAsync() => await Shell.Current.GoToAsync("notifications");

    [RelayCommand]
    private async Task OpenFriendEngagementAsync() => await Shell.Current.GoToAsync("friend-engagement");

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");
}
