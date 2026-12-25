using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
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
    private readonly IVfOverlayService _overlays;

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

    [ObservableProperty] private string _missingTitle = string.Empty;
    [ObservableProperty] private string _missingText = string.Empty;
    [ObservableProperty] private string _missingAction = string.Empty;
    private Func<Task>? _missing;

    [RelayCommand]
    private Task ResolveMissingAsync() => _missing?.Invoke() ?? Task.CompletedTask;

    public bool HasProfile => Profile is not null && !IsNotFound;
    public string DisplayName => Profile?.DisplayName ?? string.Empty;
    public string UsernameTag => Profile is not null ? $"@{Profile.Username}" : string.Empty;
    public string TitleName => Profile?.TitleName ?? AppStrings.HocVienVinaflash;
    public string CefrBandText => Profile is not null ? string.Format(AppStrings.KhoangTrinhDoFormat, Profile.EstimatedCefrBand) : string.Empty;
    public string JoinedDateText => Profile is not null ? string.Format(AppStrings.ThamGiaTuFormat, Profile.JoinedAtUtc.ToLocalTime()) : string.Empty;
    public string TotalXpText => Profile is not null ? Profile.TotalXp.ToString() : "0";
    public string StreakText => Profile?.CurrentStreak.HasValue == true ? Profile.CurrentStreak.Value.ToString() : AppStrings.DangAn;
    public string LessonsCountText => Profile is not null ? Profile.CompletedLessonsCount.ToString() : "0";
    public string FollowCountsText => Profile is not null ? string.Format(AppStrings.NguoiTheoDoiDangTheoDoiFormat, Profile.FollowersCount, Profile.FollowingCount) : string.Empty;

    public bool HasBond => Profile is { IsFriend: true } or { HasPendingRequest: true };
    public string FriendButtonText => Profile switch
    {
        { IsFriend: true } => AppStrings.HuyKetBan,
        { HasPendingRequest: true } => AppStrings.HuyLoiMoi,
        _ => AppStrings.KetBan
    };

    public string FollowButtonText => Profile?.IsFollowing == true ? AppStrings.DangTheoDoi : AppStrings.TheoDoi;
    public bool HasShowcasedBadges => ShowcasedBadges.Count > 0;

    public PublicProfileViewModel(IApiClient apiClient, IVfDialogService dialogService,
        IVfOverlayService overlays)
    {
        _apiClient = apiClient;
        _dialogService = dialogService;
        _overlays = overlays;
        Title = AppStrings.HoSoNguoiHoc;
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
        OnPropertyChanged(nameof(HasBond));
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
                // Chưa đăng nhập và không tìm thấy là hai chuyện khác nhau, mỗi chuyện có một việc nên làm
                bool guest = await _apiClient.GetMyCharacterProfileAsync() is { IsSuccess: false, ErrorCode: "HTTP_401" or "UNAUTHORIZED" };
                (MissingTitle, MissingText, MissingAction, _missing) = guest
                    ? (AppStrings.KhachHoSo, AppStrings.KhachHoSo2, AppStrings.DangNhap, () => Shell.Current.GoToAsync("auth"))
                    : (AppStrings.XemHoSoChuaDuoc, res.ErrorCode is "PROFILE_NOT_FOUND" or "HTTP_404" ? AppStrings.HoSoNayDangOChe : res.UserMessage(AppStrings.HoSoNayDangOChe), AppStrings.ThuLai2, (Func<Task>)LoadAsync);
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
                Profile.IsFriend ? AppStrings.HuyKetBan : AppStrings.ThuHoiLoiMoi,
                Profile.IsFriend
                    ? string.Format(AppStrings.BanCoChacMuonHuyKetFormat, Profile.DisplayName)
                    : string.Format(AppStrings.ThuHoiLoiMoiKetBanFormat, Profile.DisplayName),
                confirmText: AppStrings.DongY,
                cancelText: AppStrings.Dong,
                isDanger: Profile.IsFriend);
            if (!confirm) return;

            var removeRes = await _apiClient.RemoveOrCancelFriendAsync(Profile.UserId);
            if (!removeRes.IsSuccess)
            {
                ErrorMessage = removeRes.UserMessage(AppStrings.ThaoTacThatBai);
                return;
            }

            StatusMessage = Profile.IsFriend ? AppStrings.DaHuyKetBan : AppStrings.DaThuHoiLoiMoiKet;
            await LoadAsync();
            return;
        }

        var sendRes = await _apiClient.SendFriendRequestAsync(Profile.UserId);
        if (!sendRes.IsSuccess)
        {
            ErrorMessage = sendRes.UserMessage(AppStrings.KhongTheGuiLoiMoiKet);
            return;
        }

        StatusMessage = string.Format(AppStrings.DaGuiLoiMoiKetBanFormat, Profile.DisplayName);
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
            ErrorMessage = res.UserMessage(AppStrings.KhongTheCapNhatTrangThai);
            return;
        }

        StatusMessage = res.Value.IsFollowing
            ? string.Format(AppStrings.DaTheoDoiFormat, Profile.DisplayName)
            : string.Format(AppStrings.DaBoTheoDoiFormat, Profile.DisplayName);
        await LoadAsync();
    }

    [RelayCommand]
    private async Task BlockUserAsync()
    {
        if (Profile is null || IsBusy) return;

        bool confirm = await _dialogService.ConfirmAsync(
            AppStrings.ChanNguoiDung,
            string.Format(AppStrings.KhiChanHaiBanSeKhongFormat, Profile.DisplayName),
            confirmText: AppStrings.ChanNgay,
            cancelText: AppStrings.Cancel,
            isDanger: true);

        if (!confirm) return;

        var res = await _apiClient.BlockUserAsync(Profile.UserId);
        if (!res.IsSuccess)
        {
            ErrorMessage = res.UserMessage(AppStrings.KhongTheChanNguoiDungNay);
            return;
        }

        string done = string.Format(AppStrings.BanDaChanFormat, Profile.DisplayName);
        await Shell.Current.GoToAsync("..");
        _overlays.Toast(done);
    }

    [RelayCommand]
    private async Task ReportUserAsync()
    {
        if (Profile is null || IsBusy || Shell.Current is null) return;

        string? choice = await _dialogService.ChooseAsync(
            AppStrings.ChonLyDoBaoCao,
            [AppStrings.TenHienThiKhongPhuHop, AppStrings.SpamLamPhien, AppStrings.QuayRoi, AppStrings.NghiVanGianLan, AppStrings.LyDoKhac]);

        if (string.IsNullOrWhiteSpace(choice)) return;

        ReportReason reason = choice switch
        {
            _ when choice == AppStrings.TenHienThiKhongPhuHop => ReportReason.InappropriateName,
            _ when choice == AppStrings.SpamLamPhien => ReportReason.Spam,
            _ when choice == AppStrings.QuayRoi => ReportReason.Harassment,
            _ when choice == AppStrings.NghiVanGianLan => ReportReason.Cheating,
            _ => ReportReason.Other
        };

        var res = await _apiClient.ReportUserAsync(new CreateUserReportRequest(Profile.UserId, reason, choice));
        if (!res.IsSuccess)
        {
            ErrorMessage = res.UserMessage(AppStrings.KhongTheGuiBaoCao);
            return;
        }

        StatusMessage = AppStrings.DaGuiBaoCaoCamOn;
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");
}
