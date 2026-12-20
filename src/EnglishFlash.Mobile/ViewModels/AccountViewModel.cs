using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;

namespace EnglishFlash.Mobile.ViewModels;

public partial class AccountViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITokenStorageService _tokenStorage;
    private readonly ISyncService _syncService;

    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private bool _isRegisterMode;

    [ObservableProperty]
    private string _apiBaseUrl = string.Empty;

    [ObservableProperty]
    private string _email = string.Empty;

    [ObservableProperty]
    private string _password = string.Empty;

    [ObservableProperty]
    private string _displayName = string.Empty;

    [ObservableProperty]
    private string _userDisplayName = string.Empty;

    [ObservableProperty]
    private string _userEmail = string.Empty;

    [ObservableProperty]
    private string _userRolesText = string.Empty;

    [ObservableProperty]
    private string _lastSyncText = "Chưa từng đồng bộ";

    [ObservableProperty]
    private string _syncStatusMessage = string.Empty;

    [ObservableProperty]
    private bool _isSyncing;

    public string AuthSubmitText => IsRegisterMode ? "Tạo tài khoản" : "Đăng nhập";
    public string SwitchModeText => IsRegisterMode ? "Đã có tài khoản? Đăng nhập" : "Chưa có tài khoản? Đăng ký ngay";

    public AccountViewModel(
        IApiClient apiClient,
        ITokenStorageService tokenStorage,
        ISyncService syncService)
    {
        _apiClient = apiClient;
        _tokenStorage = tokenStorage;
        _syncService = syncService;
        Title = "Tài khoản & Đồng bộ";
    }

    partial void OnIsRegisterModeChanged(bool value)
    {
        OnPropertyChanged(nameof(AuthSubmitText));
        OnPropertyChanged(nameof(SwitchModeText));
        ErrorMessage = null;
    }

    [RelayCommand]
    public async Task LoadStateAsync()
    {
        ApiBaseUrl = _tokenStorage.GetApiBaseUrl();
        var token = await _tokenStorage.GetAccessTokenAsync();
        var user = await _tokenStorage.GetCachedUserAsync();

        IsLoggedIn = !string.IsNullOrWhiteSpace(token) && user is not null;
        if (IsLoggedIn && user is not null)
        {
            UserDisplayName = user.DisplayName;
            UserEmail = user.Email;
            UserRolesText = string.Join(", ", user.Roles);
        }

        UpdateLastSyncLabel();
    }

    [RelayCommand]
    private void ToggleAuthMode()
    {
        IsRegisterMode = !IsRegisterMode;
    }

    [RelayCommand]
    private void SaveServerUrl()
    {
        if (string.IsNullOrWhiteSpace(ApiBaseUrl))
        {
            ErrorMessage = "URL máy chủ không được để trống.";
            return;
        }

        _tokenStorage.SetApiBaseUrl(ApiBaseUrl);
        SyncStatusMessage = $"Đã lưu địa chỉ API: {_tokenStorage.GetApiBaseUrl()}";
        ErrorMessage = null;
    }

    [RelayCommand]
    private async Task SubmitAuthAsync()
    {
        if (IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        SyncStatusMessage = string.Empty;

        try
        {
            IsBusy = true;
            _tokenStorage.SetApiBaseUrl(ApiBaseUrl);

            var result = IsRegisterMode
                ? await _apiClient.RegisterAsync(new RegisterRequest(Email.Trim(), Password, DisplayName.Trim()))
                : await _apiClient.LoginAsync(new LoginRequest(Email.Trim(), Password));

            if (!result.IsSuccess || result.Value is null)
            {
                ErrorMessage = result.ErrorMessage ?? "Xác thực thất bại.";
                return;
            }

            await _tokenStorage.SaveSessionAsync(result.Value);
            Password = string.Empty;
            await LoadStateAsync();
            SyncStatusMessage = "Đăng nhập thành công! Bạn có thể bấm Đồng bộ ngay.";
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi kết nối: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task SyncNowAsync()
    {
        if (IsSyncing || IsBusy)
        {
            return;
        }

        ErrorMessage = null;
        try
        {
            IsSyncing = true;
            _tokenStorage.SetApiBaseUrl(ApiBaseUrl);

            var summary = await _syncService.SyncNowAsync();
            if (!summary.IsSuccess)
            {
                ErrorMessage = summary.Message;
                return;
            }

            SyncStatusMessage = summary.Message;
            UpdateLastSyncLabel();
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi đồng bộ: {ex.Message}";
        }
        finally
        {
            IsSyncing = false;
        }
    }

    [RelayCommand]
    private async Task LogoutAsync()
    {
        if (IsBusy)
        {
            return;
        }

        try
        {
            IsBusy = true;
            var refreshToken = await _tokenStorage.GetRefreshTokenAsync();
            if (!string.IsNullOrWhiteSpace(refreshToken))
            {
                await _apiClient.LogoutAsync(refreshToken);
            }

            await _tokenStorage.ClearSessionAsync();
            SyncStatusMessage = "Đã đăng xuất. Dữ liệu offline trên máy vẫn được giữ nguyên.";
            ErrorMessage = null;
            await LoadStateAsync();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void UpdateLastSyncLabel()
    {
        var lastUtc = _syncService.LastSyncedAtUtc;
        LastSyncText = lastUtc.HasValue
            ? $"Lần đồng bộ cuối: {lastUtc.Value.ToLocalTime():HH:mm:ss dd/MM/yyyy}"
            : "Chưa từng đồng bộ";
    }
}
