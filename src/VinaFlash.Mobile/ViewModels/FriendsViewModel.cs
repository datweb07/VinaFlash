using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class FriendItemViewModel
{
    public FriendSummaryDto Model { get; }
    public Guid UserId => Model.UserId;
    public string DisplayName => Model.DisplayName;
    public string UsernameText => $"@{Model.Username}";
    public string SubtitleText => string.IsNullOrWhiteSpace(Model.TitleName)
        ? $"{Model.TotalXp} XP" + (Model.CurrentStreak.HasValue ? $" • {Model.CurrentStreak.Value} ngày streak" : " • Ẩn streak")
        : $"{Model.TitleName} • {Model.TotalXp} XP" + (Model.CurrentStreak.HasValue ? $" • 🔥 {Model.CurrentStreak.Value}" : "");
    public string Initials => string.IsNullOrWhiteSpace(Model.DisplayName)
        ? "VF"
        : Model.DisplayName.Trim()[..1].ToUpperInvariant();

    public FriendItemViewModel(FriendSummaryDto model) => Model = model;
}

public sealed class FriendRequestItemViewModel
{
    public FriendRequestDto Model { get; }
    public Guid FriendshipId => Model.FriendshipId;
    public Guid OtherUserId => Model.OtherUserId;
    public string DisplayName => Model.DisplayName;
    public string UsernameText => $"@{Model.Username}";
    public bool IsIncoming => Model.IsIncoming;
    public bool IsOutgoing => !Model.IsIncoming;
    public string DirectionLabel => Model.IsIncoming ? "Muốn kết bạn với bạn" : "Đang chờ đối phương chấp nhận";
    public string Initials => string.IsNullOrWhiteSpace(Model.DisplayName)
        ? "VF"
        : Model.DisplayName.Trim()[..1].ToUpperInvariant();

    public FriendRequestItemViewModel(FriendRequestDto model) => Model = model;
}

public sealed class SearchUserItemViewModel
{
    public UserSearchResultDto Model { get; }
    public Guid UserId => Model.UserId;
    public string DisplayName => Model.DisplayName;
    public string Username => Model.Username;
    public string UsernameText => $"@{Model.Username}";
    public string TitleText => string.IsNullOrWhiteSpace(Model.TitleName) ? "Học viên VinaFlash" : Model.TitleName;
    public string Initials => string.IsNullOrWhiteSpace(Model.DisplayName)
        ? "VF"
        : Model.DisplayName.Trim()[..1].ToUpperInvariant();

    public bool CanSendRequest => Model.RelationshipStatus is null;
    public bool IsPending => Model.RelationshipStatus == FriendshipStatus.Pending;
    public bool IsAlreadyFriend => Model.RelationshipStatus == FriendshipStatus.Accepted;
    public string StatusBadgeText => Model.RelationshipStatus switch
    {
        FriendshipStatus.Accepted => "Đã là bạn bè",
        FriendshipStatus.Pending => Model.IsIncomingRequest ? "Đang gửi lời mời cho bạn" : "Đã gửi lời mời",
        _ => string.Empty
    };

    public SearchUserItemViewModel(UserSearchResultDto model) => Model = model;
}

public partial class FriendsViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly IVfDialogService _dialogService;

    [ObservableProperty]
    private string _activeTab = "Friends";

    [ObservableProperty]
    private bool _isOffline;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private string _searchQuery = string.Empty;

    [ObservableProperty]
    private bool _hasSearched;

    [ObservableProperty]
    private string _myUsername = string.Empty;

    [ObservableProperty]
    private string _myFriendCode = "----";

    // Privacy settings
    [ObservableProperty]
    private ProfileVisibility _selectedVisibility = ProfileVisibility.Private;

    [ObservableProperty]
    private bool _showStreakOnProfile = true;

    [ObservableProperty]
    private bool _showActivityOnFeed;

    public ObservableCollection<FriendItemViewModel> Friends { get; } = new();
    public ObservableCollection<FriendRequestItemViewModel> IncomingRequests { get; } = new();
    public ObservableCollection<FriendRequestItemViewModel> OutgoingRequests { get; } = new();
    public ObservableCollection<SearchUserItemViewModel> SearchResults { get; } = new();

    public bool IsFriendsTab => ActiveTab == "Friends";
    public bool IsRequestsTab => ActiveTab == "Requests";
    public bool IsSearchTab => ActiveTab == "Search";
    public bool IsPrivacyTab => ActiveTab == "Privacy";

    public ComponentTone FriendsTabTone => IsFriendsTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone RequestsTabTone => IsRequestsTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone SearchTabTone => IsSearchTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone PrivacyTabTone => IsPrivacyTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public ComponentTone PrivateTone => SelectedVisibility == ProfileVisibility.Private ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone FriendsOnlyTone => SelectedVisibility == ProfileVisibility.FriendsOnly ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone PublicTone => SelectedVisibility == ProfileVisibility.Public ? ComponentTone.Accent : ComponentTone.Neutral;

    public string RequestsTabLabel => IncomingRequests.Count > 0 ? $"Lời mời ({IncomingRequests.Count})" : "Lời mời";
    public bool HasNoFriends => !IsBusy && Friends.Count == 0;
    public bool HasNoIncoming => IncomingRequests.Count == 0;
    public bool HasNoOutgoing => OutgoingRequests.Count == 0;
    public bool HasNoSearchResults => HasSearched && !IsBusy && SearchResults.Count == 0;

    public FriendsViewModel(IApiClient apiClient, IVfDialogService dialogService)
    {
        _apiClient = apiClient;
        _dialogService = dialogService;
        Title = "Bạn bè";
    }

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsFriendsTab));
        OnPropertyChanged(nameof(IsRequestsTab));
        OnPropertyChanged(nameof(IsSearchTab));
        OnPropertyChanged(nameof(IsPrivacyTab));
        OnPropertyChanged(nameof(FriendsTabTone));
        OnPropertyChanged(nameof(RequestsTabTone));
        OnPropertyChanged(nameof(SearchTabTone));
        OnPropertyChanged(nameof(PrivacyTabTone));
    }

    partial void OnSelectedVisibilityChanged(ProfileVisibility value)
    {
        OnPropertyChanged(nameof(PrivateTone));
        OnPropertyChanged(nameof(FriendsOnlyTone));
        OnPropertyChanged(nameof(PublicTone));
    }

    [RelayCommand]
    private void SelectTab(string tab) => ActiveTab = tab;

    [RelayCommand]
    private void SelectVisibility(string visibilityName)
    {
        if (Enum.TryParse<ProfileVisibility>(visibilityName, out var parsed))
        {
            SelectedVisibility = parsed;
        }
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            IsOffline = false;

            var friendsTask = _apiClient.GetFriendsAsync();
            var requestsTask = _apiClient.GetPendingFriendRequestsAsync();
            var privacyTask = _apiClient.GetPrivacySettingsAsync();
            var myProfileTask = _apiClient.GetMyCharacterProfileAsync();

            await Task.WhenAll(friendsTask, requestsTask, privacyTask, myProfileTask);

            if (!friendsTask.Result.IsSuccess)
            {
                if (friendsTask.Result.ErrorCode is "NETWORK_ERROR" or "NOT_AUTHENTICATED")
                {
                    IsOffline = true;
                    ErrorMessage = friendsTask.Result.ErrorCode == "NOT_AUTHENTICATED"
                        ? "Vui lòng đăng nhập để kết nối bạn bè."
                        : "Không có kết nối mạng. Tính năng bạn bè cần kết nối máy chủ.";
                }
                else
                {
                    ErrorMessage = friendsTask.Result.ErrorMessage ?? "Không tải được danh sách bạn bè.";
                }
                return;
            }

            Friends.Clear();
            foreach (var f in friendsTask.Result.Value ?? Array.Empty<FriendSummaryDto>())
            {
                Friends.Add(new FriendItemViewModel(f));
            }

            IncomingRequests.Clear();
            OutgoingRequests.Clear();
            if (requestsTask.Result.IsSuccess && requestsTask.Result.Value is not null)
            {
                foreach (var r in requestsTask.Result.Value)
                {
                    if (r.IsIncoming) IncomingRequests.Add(new FriendRequestItemViewModel(r));
                    else OutgoingRequests.Add(new FriendRequestItemViewModel(r));
                }
            }

            if (privacyTask.Result.IsSuccess && privacyTask.Result.Value is not null)
            {
                SelectedVisibility = privacyTask.Result.Value.Visibility;
                ShowStreakOnProfile = privacyTask.Result.Value.ShowStreakOnProfile;
                ShowActivityOnFeed = privacyTask.Result.Value.ShowActivityOnFeed;
            }

            if (myProfileTask.Result.IsSuccess && myProfileTask.Result.Value is not null)
            {
                MyUsername = myProfileTask.Result.Value.Username;
                MyFriendCode = myProfileTask.Result.Value.FriendCode;
            }

            RefreshEmptyFlags();
        }
        finally
        {
            IsBusy = false;
            RefreshEmptyFlags();
        }
    }

    [RelayCommand]
    private async Task SearchAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        if (SocialPrivacyPolicy.IsLikelyEmailQuery(SearchQuery))
        {
            ErrorMessage = "Không hỗ trợ tìm theo email vì lý do bảo mật. Hãy nhập username hoặc mã kết bạn.";
            return;
        }

        if (string.IsNullOrWhiteSpace(SearchQuery) || SearchQuery.Trim().Length < 2)
        {
            ErrorMessage = "Nhập ít nhất 2 ký tự (username hoặc mã kết bạn).";
            return;
        }

        try
        {
            IsBusy = true;
            var res = await _apiClient.SearchUsersAsync(SearchQuery.Trim());
            HasSearched = true;
            SearchResults.Clear();

            if (!res.IsSuccess)
            {
                ErrorMessage = res.ErrorMessage ?? "Tìm kiếm thất bại.";
                return;
            }

            foreach (var user in res.Value ?? Array.Empty<UserSearchResultDto>())
            {
                SearchResults.Add(new SearchUserItemViewModel(user));
            }
        }
        finally
        {
            IsBusy = false;
            RefreshEmptyFlags();
        }
    }

    [RelayCommand]
    private async Task SendRequestAsync(SearchUserItemViewModel? item)
    {
        if (item is null || IsBusy) return;

        ErrorMessage = null;
        var res = await _apiClient.SendFriendRequestAsync(item.UserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể gửi lời mời kết bạn.";
            return;
        }

        StatusMessage = $"Đã gửi lời mời kết bạn tới {item.DisplayName}!";
        await SearchAsync();
        await LoadAsync();
    }

    [RelayCommand]
    private async Task AcceptRequestAsync(FriendRequestItemViewModel? item)
    {
        if (item is null || IsBusy) return;

        ErrorMessage = null;
        var res = await _apiClient.RespondFriendRequestAsync(item.FriendshipId, accept: true);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể chấp nhận lời mời.";
            return;
        }

        StatusMessage = $"Bạn và {item.DisplayName} đã trở thành bạn bè!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task DeclineRequestAsync(FriendRequestItemViewModel? item)
    {
        if (item is null || IsBusy) return;

        ErrorMessage = null;
        var res = await _apiClient.RespondFriendRequestAsync(item.FriendshipId, accept: false);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể từ chối lời mời.";
            return;
        }

        StatusMessage = "Đã từ chối lời mời kết bạn.";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task CancelOutgoingRequestAsync(FriendRequestItemViewModel? item)
    {
        if (item is null || IsBusy) return;

        ErrorMessage = null;
        var res = await _apiClient.RemoveOrCancelFriendAsync(item.OtherUserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể hủy lời mời.";
            return;
        }

        StatusMessage = $"Đã hủy lời mời gửi tới {item.DisplayName}.";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task RemoveFriendAsync(FriendItemViewModel? item)
    {
        if (item is null || IsBusy) return;

        bool confirm = await _dialogService.ConfirmAsync(
            "Hủy kết bạn",
            $"Bạn có chắc muốn hủy kết bạn với {item.DisplayName}?",
            confirmText: "Hủy kết bạn",
            cancelText: "Giữ lại",
            isDanger: true);

        if (!confirm) return;

        ErrorMessage = null;
        var res = await _apiClient.RemoveOrCancelFriendAsync(item.UserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể hủy kết bạn.";
            return;
        }

        StatusMessage = $"Đã hủy kết bạn với {item.DisplayName}.";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task OpenPublicProfileAsync(string? username)
    {
        if (string.IsNullOrWhiteSpace(username)) return;
        await Shell.Current.GoToAsync($"public-profile?username={Uri.EscapeDataString(username)}");
    }

    [RelayCommand]
    private async Task ShareInviteAsync()
    {
        string text = $"Học tiếng Anh cùng mình trên VinaFlash nhé! Tìm mình bằng mã kết bạn: {MyFriendCode} (hoặc username @{MyUsername}).";
        await Share.Default.RequestAsync(new ShareTextRequest
        {
            Title = "Mời bạn học VinaFlash",
            Text = text
        });
    }

    [RelayCommand]
    private async Task SavePrivacyAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            var res = await _apiClient.UpdatePrivacySettingsAsync(new PrivacySettingsDto(
                SelectedVisibility,
                ShowStreakOnProfile,
                ShowActivityOnFeed));

            if (!res.IsSuccess)
            {
                ErrorMessage = res.ErrorMessage ?? "Không lưu được cài đặt quyền riêng tư.";
                return;
            }

            StatusMessage = "Đã lưu cài đặt quyền riêng tư!";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");

    private void RefreshEmptyFlags()
    {
        OnPropertyChanged(nameof(RequestsTabLabel));
        OnPropertyChanged(nameof(HasNoFriends));
        OnPropertyChanged(nameof(HasNoIncoming));
        OnPropertyChanged(nameof(HasNoOutgoing));
        OnPropertyChanged(nameof(HasNoSearchResults));
    }
}
