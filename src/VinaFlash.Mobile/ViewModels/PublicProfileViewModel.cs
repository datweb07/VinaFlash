using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

[QueryProperty(nameof(Username), "username")]
public partial class PublicProfileViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly IVfDialogService _dialogService;

    [ObservableProperty]
    private string _username = string.Empty;

    [ObservableProperty]
    private PublicUserProfileDto? _profile;

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _isNotFound;

    public ObservableCollection<ShowcasedBadgeDto> ShowcasedBadges { get; } = new();

    public event EventHandler<AvatarConfigDto>? AvatarUpdated;

    public bool HasProfile => Profile is not null && !IsNotFound;
    public string DisplayName => Profile?.DisplayName ?? string.Empty;
    public string UsernameTag => Profile is not null ? $"@{Profile.Username}" : string.Empty;
    public string TitleName => Profile?.TitleName ?? "Học viên VinaFlash";
    public string CefrBandText => Profile is not null ? $"Khoảng trình độ: {Profile.EstimatedCefrBand}" : string.Empty;
    public string JoinedDateText => Profile is not null ? $"Tham gia từ {Profile.JoinedAtUtc.ToLocalTime():dd/MM/yyyy}" : string.Empty;
    public string TotalXpText => Profile is not null ? Profile.TotalXp.ToString() : "0";
    public string StreakText => Profile?.CurrentStreak.HasValue == true ? Profile.CurrentStreak.Value.ToString() : "Đang ẩn";
    public string LessonsCountText => Profile is not null ? Profile.CompletedLessonsCount.ToString() : "0";
    public string FollowCountsText => Profile is not null ? $"{Profile.FollowersCount} người theo dõi • Đang theo dõi {Profile.FollowingCount}" : string.Empty;

    public string FriendButtonText => Profile switch
    {
        { IsFriend: true } => "Hủy kết bạn",
        { HasPendingRequest: true } => "Hủy lời mời",
        _ => "Kết bạn"
    };

    public string FollowButtonText => Profile?.IsFollowing == true ? "Đang theo dõi" : "Theo dõi";
    public bool HasShowcasedBadges => ShowcasedBadges.Count > 0;

    public PublicProfileViewModel(IApiClient apiClient, IVfDialogService dialogService)
    {
        _apiClient = apiClient;
        _dialogService = dialogService;
        Title = "Hồ sơ người học";
    }

    partial void OnUsernameChanged(string value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            _ = LoadAsync();
        }
    }

    partial void OnProfileChanged(PublicUserProfileDto? value)
    {
        OnPropertyChanged(nameof(HasProfile));
        OnPropertyChanged(nameof(DisplayName));
        OnPropertyChanged(nameof(UsernameTag));
        OnPropertyChanged(nameof(TitleName));
        OnPropertyChanged(nameof(CefrBandText));
        OnPropertyChanged(nameof(JoinedDateText));
        OnPropertyChanged(nameof(TotalXpText));
        OnPropertyChanged(nameof(StreakText));
        OnPropertyChanged(nameof(LessonsCountText));
        OnPropertyChanged(nameof(FollowCountsText));
        OnPropertyChanged(nameof(FriendButtonText));
        OnPropertyChanged(nameof(FollowButtonText));
        OnPropertyChanged(nameof(HasShowcasedBadges));
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy || string.IsNullOrWhiteSpace(Username)) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;
            IsNotFound = false;

            var res = await _apiClient.GetPublicProfileByUsernameAsync(Username);
            if (!res.IsSuccess || res.Value is null)
            {
                Profile = null;
                IsNotFound = true;
                ErrorMessage = res.ErrorMessage ?? "Hồ sơ này đang ở chế độ riêng tư hoặc không tồn tại.";
                return;
            }

            Profile = res.Value;
            ShowcasedBadges.Clear();
            foreach (var b in res.Value.ShowcasedBadges)
            {
                ShowcasedBadges.Add(b);
            }
            OnPropertyChanged(nameof(HasShowcasedBadges));
            AvatarUpdated?.Invoke(this, res.Value.Avatar);
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task ToggleFriendAsync()
    {
        if (Profile is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        if (Profile.IsFriend || Profile.HasPendingRequest)
        {
            bool confirm = await _dialogService.ConfirmAsync(
                Profile.IsFriend ? "Hủy kết bạn" : "Thu hồi lời mời",
                Profile.IsFriend
                    ? $"Bạn có chắc muốn hủy kết bạn với {Profile.DisplayName}?"
                    : $"Thu hồi lời mời kết bạn đã gửi tới {Profile.DisplayName}?",
                confirmText: "Đồng ý",
                cancelText: "Đóng",
                isDanger: Profile.IsFriend);
            if (!confirm) return;

            var removeRes = await _apiClient.RemoveOrCancelFriendAsync(Profile.UserId);
            if (!removeRes.IsSuccess)
            {
                ErrorMessage = removeRes.ErrorMessage ?? "Thao tác thất bại.";
                return;
            }

            StatusMessage = Profile.IsFriend ? "Đã hủy kết bạn." : "Đã thu hồi lời mời kết bạn.";
            await LoadAsync();
            return;
        }

        var sendRes = await _apiClient.SendFriendRequestAsync(Profile.UserId);
        if (!sendRes.IsSuccess)
        {
            ErrorMessage = sendRes.ErrorMessage ?? "Không thể gửi lời mời kết bạn.";
            return;
        }

        StatusMessage = $"Đã gửi lời mời kết bạn tới {Profile.DisplayName}!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ToggleFollowAsync()
    {
        if (Profile is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.ToggleFollowAsync(Profile.UserId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể cập nhật trạng thái theo dõi.";
            return;
        }

        StatusMessage = res.Value.IsFollowing
            ? $"Đã theo dõi {Profile.DisplayName}."
            : $"Đã bỏ theo dõi {Profile.DisplayName}.";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task BlockUserAsync()
    {
        if (Profile is null || IsBusy) return;

        bool confirm = await _dialogService.ConfirmAsync(
            "Chặn người dùng",
            $"Khi chặn {Profile.DisplayName}, hai bạn sẽ không thấy hồ sơ, không tìm thấy nhau và tự động hủy theo dõi/kết bạn.",
            confirmText: "Chặn ngay",
            cancelText: "Hủy",
            isDanger: true);

        if (!confirm) return;

        var res = await _apiClient.BlockUserAsync(Profile.UserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể chặn người dùng này.";
            return;
        }

        await _dialogService.AlertAsync("Đã chặn", $"Bạn đã chặn {Profile.DisplayName}.");
        await Shell.Current.GoToAsync("..");
    }

    [RelayCommand]
    private async Task ReportUserAsync()
    {
        if (Profile is null || IsBusy || Shell.Current is null) return;

        string? choice = await Shell.Current.DisplayActionSheetAsync(
            "Chọn lý do báo cáo",
            "Hủy",
            null,
            "Tên hiển thị không phù hợp",
            "Spam / Làm phiền",
            "Quấy rối",
            "Nghi vấn gian lận",
            "Lý do khác");

        if (string.IsNullOrWhiteSpace(choice) || choice == "Hủy") return;

        ReportReason reason = choice switch
        {
            "Tên hiển thị không phù hợp" => ReportReason.InappropriateName,
            "Spam / Làm phiền" => ReportReason.Spam,
            "Quấy rối" => ReportReason.Harassment,
            "Nghi vấn gian lận" => ReportReason.Cheating,
            _ => ReportReason.Other
        };

        var res = await _apiClient.ReportUserAsync(new CreateUserReportRequest(Profile.UserId, reason, choice));
        if (!res.IsSuccess)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể gửi báo cáo.";
            return;
        }

        StatusMessage = "Đã gửi báo cáo. Cảm ơn bạn đã góp phần giữ môi trường học tập an toàn!";
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");
}
