using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public partial class AccountViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ITokenStorageService _tokenStorage;
    private readonly ISyncService _syncService;
    private readonly ILocalLearningRepository _learningRepository;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly IAppPreferencesService _appPreferences;
    private readonly IDailyReminderService _reminderService;
    private readonly IAutoSyncCoordinator _autoSync;

    [ObservableProperty]
    private bool _isLoggedIn;

    [ObservableProperty]
    private bool _isRegisterMode;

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

    // Cài đặt học tập & trải nghiệm (Giai đoạn 6)
    [ObservableProperty]
    private int _selectedDailyGoalXp = 20;

    [ObservableProperty]
    private bool _hapticEnabled = true;

    [ObservableProperty]
    private bool _soundEnabled = true;

    [ObservableProperty]
    private bool _reduceMotionEnabled;

    [ObservableProperty]
    private bool _highContrastEnabled;

    public bool IsDebugBuild =>
#if DEBUG
        true;
#else
        false;
#endif

    [ObservableProperty]
    private bool _dailyReminderEnabled;

    [ObservableProperty]
    private string _dailyReminderTime = "20:00";

    [ObservableProperty]
    private string _reminderStatusMessage = string.Empty;

    [ObservableProperty]
    private int _currentStreak;

    [ObservableProperty]
    private int _totalXp;

    [ObservableProperty]
    private int _coins;

    [ObservableProperty]
    private int _gems;

    [ObservableProperty]
    private int _heartsCount = 5;

    [ObservableProperty]
    private bool _isDarkMode;

    [ObservableProperty]
    private bool _showHeartsEnabled = true;

    public string ProfileHeaderName => IsLoggedIn && !string.IsNullOrWhiteSpace(UserDisplayName)
        ? UserDisplayName
        : "Học viên VinaFlash";

    public string AuthSubmitText => IsRegisterMode ? "Tạo tài khoản" : "Đăng nhập";
    public string SwitchModeText => IsRegisterMode ? "Đã có tài khoản? Đăng nhập" : "Chưa có tài khoản? Đăng ký ngay";

    public ComponentTone Goal10Tone => SelectedDailyGoalXp == 10 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Goal20Tone => SelectedDailyGoalXp == 20 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Goal30Tone => SelectedDailyGoalXp == 30 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Goal50Tone => SelectedDailyGoalXp == 50 ? ComponentTone.Accent : ComponentTone.Neutral;

    public AccountViewModel(
        IApiClient apiClient,
        ITokenStorageService tokenStorage,
        ISyncService syncService,
        ILocalLearningRepository learningRepository,
        ILocalWalletRepository walletRepository,
        IAppPreferencesService appPreferences,
        IDailyReminderService reminderService,
        IAutoSyncCoordinator autoSync)
    {
        _apiClient = apiClient;
        _tokenStorage = tokenStorage;
        _syncService = syncService;
        _learningRepository = learningRepository;
        _walletRepository = walletRepository;
        _appPreferences = appPreferences;
        _reminderService = reminderService;
        _autoSync = autoSync;
        _walletRepository.WalletChanged += (_, w) =>
        {
            MainThread.BeginInvokeOnMainThread(() =>
            {
                Coins = w.Coins;
                Gems = w.Gems;
            });
        };
        Title = "Hồ sơ";
    }

    partial void OnIsRegisterModeChanged(bool value)
    {
        OnPropertyChanged(nameof(AuthSubmitText));
        OnPropertyChanged(nameof(SwitchModeText));
        ErrorMessage = null;
    }

    partial void OnSelectedDailyGoalXpChanged(int value)
    {
        OnPropertyChanged(nameof(Goal10Tone));
        OnPropertyChanged(nameof(Goal20Tone));
        OnPropertyChanged(nameof(Goal30Tone));
        OnPropertyChanged(nameof(Goal50Tone));
    }

    partial void OnHapticEnabledChanged(bool value) => _appPreferences.HapticEnabled = value;
    partial void OnSoundEnabledChanged(bool value) => _appPreferences.SoundEnabled = value;
    partial void OnReduceMotionEnabledChanged(bool value) => _appPreferences.ReduceMotionEnabled = value;

    partial void OnHighContrastEnabledChanged(bool value)
    {
        _appPreferences.HighContrastEnabled = value;
        Components.DesignTheme.SetHighContrast(value);
    }

    partial void OnIsDarkModeChanged(bool value)
    {
        var app = Microsoft.Maui.Controls.Application.Current;
        if (app is not null)
        {
            var desired = value ? AppTheme.Dark : AppTheme.Light;
            if (app.UserAppTheme != desired)
            {
                app.UserAppTheme = desired;
            }
        }
    }

    partial void OnIsLoggedInChanged(bool value) => OnPropertyChanged(nameof(ProfileHeaderName));
    partial void OnUserDisplayNameChanged(string value) => OnPropertyChanged(nameof(ProfileHeaderName));

    [RelayCommand]
    public async Task LoadStateAsync()
    {
        var token = await _tokenStorage.GetAccessTokenAsync();
        var user = await _tokenStorage.GetCachedUserAsync();

        IsLoggedIn = !string.IsNullOrWhiteSpace(token) && user is not null;
        if (IsLoggedIn && user is not null)
        {
            UserDisplayName = user.DisplayName;
            UserEmail = user.Email;
            UserRolesText = string.Join(", ", user.Roles);
        }

        var localStats = await _learningRepository.GetProfileStatsAsync();
        var cachedWallet = await _walletRepository.GetCachedWalletAsync();
        CurrentStreak = localStats.CurrentStreak;
        TotalXp = localStats.TotalXp;
        Coins = cachedWallet.Coins;
        Gems = cachedWallet.Gems;
        SelectedDailyGoalXp = localStats.DailyGoalXp;
        WidgetStateBridge.UpdateWidgetSnapshot(CurrentStreak, localStats.TodayXp, SelectedDailyGoalXp, localStats.StreakValidThroughLocal);
        IsDarkMode = Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;
        HapticEnabled = _appPreferences.HapticEnabled;
        SoundEnabled = _appPreferences.SoundEnabled;
        ReduceMotionEnabled = _appPreferences.ReduceMotionEnabled;
        HighContrastEnabled = _appPreferences.HighContrastEnabled;
        DailyReminderEnabled = _appPreferences.DailyReminderEnabled;
        DailyReminderTime = _appPreferences.DailyReminderTime;

        UpdateLastSyncLabel();
    }

    [RelayCommand]
    private async Task SelectDailyGoalAsync(string? goalText)
    {
        if (!int.TryParse(goalText, out int goal)) return;
        SelectedDailyGoalXp = goal;

        await _learningRepository.UpdatePreferencesLocallyAsync(goal, "Asia/Ho_Chi_Minh");
        var updatedStats = await _learningRepository.GetProfileStatsAsync();
        WidgetStateBridge.UpdateWidgetSnapshot(updatedStats.CurrentStreak, updatedStats.TodayXp, goal, updatedStats.StreakValidThroughLocal);
        _autoSync.ScheduleSync();

        if (IsLoggedIn)
        {
            await _apiClient.UpdateLearningPreferencesAsync(
                new UpdateLearningPreferencesRequest(goal, "Asia/Ho_Chi_Minh"));
        }

        SyncStatusMessage = $"Đã lưu mục tiêu hằng ngày: {goal} XP.";
    }

    [RelayCommand]
    private async Task ToggleDailyReminderAsync()
    {
        bool next = !DailyReminderEnabled;
        var (granted, msg) = await _reminderService.ConfigureDailyReminderAsync(next, DailyReminderTime);
        DailyReminderEnabled = granted && next;
        _appPreferences.DailyReminderEnabled = DailyReminderEnabled;
        _appPreferences.DailyReminderTime = DailyReminderTime;
        ReminderStatusMessage = msg;
    }

    [RelayCommand]
    private void ToggleAuthMode() => IsRegisterMode = !IsRegisterMode;

    [RelayCommand]
    private async Task OpenPrivacyComplianceAsync()
    {
        await Shell.Current.GoToAsync("privacy-compliance");
    }

    [RelayCommand]
    private async Task OpenAiTutorAsync()
    {
        await Shell.Current.GoToAsync("ai-tutor");
    }

    [RelayCommand]
    private async Task OpenNotificationsAsync()
    {
        await Shell.Current.GoToAsync("notifications");
    }

    [RelayCommand]
    private async Task OpenRichContentAsync()
    {
        await Shell.Current.GoToAsync("rich-content");
    }

    [RelayCommand]
    private async Task OpenPersonalizationAsync()
    {
        await Shell.Current.GoToAsync("personalization");
    }

    [RelayCommand]
    private async Task OpenSeasonalEventsAsync()
    {
        await Shell.Current.GoToAsync("seasonal-events");
    }

    [RelayCommand]
    private async Task OpenFriendEngagementAsync()
    {
        await Shell.Current.GoToAsync("friend-engagement");
    }

    [RelayCommand]
    private async Task OpenFeedAsync()
    {
        await Shell.Current.GoToAsync("feed");
    }

    [RelayCommand]
    private async Task OpenFriendsAsync()
    {
        await Shell.Current.GoToAsync("friends");
    }

    [RelayCommand]
    private async Task OpenTrophyAndQuestsAsync()
    {
        await Shell.Current.GoToAsync("trophy-quests");
    }

    [RelayCommand]
    private async Task OpenCharacterAsync()
    {
        await Shell.Current.GoToAsync("character");
    }

    [RelayCommand]
    private async Task OpenPracticeCenterAsync()
    {
        await Shell.Current.GoToAsync("practice-center");
    }

    [RelayCommand]
    private async Task OpenShadowingAsync()
    {
        await Shell.Current.GoToAsync("shadowing");
    }

    [RelayCommand]
    private async Task OpenComponentGalleryAsync()
    {
#if DEBUG
        await Shell.Current.GoToAsync("component-gallery");
#else
        await Task.CompletedTask;
#endif
    }

    [RelayCommand]
    private async Task OpenRewardPlaygroundAsync()
    {
#if DEBUG
        await Shell.Current.GoToAsync("reward-playground");
#else
        await Task.CompletedTask;
#endif
    }

    [RelayCommand]
    private async Task SubmitAuthAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        SyncStatusMessage = string.Empty;

        try
        {
            IsBusy = true;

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
        if (IsSyncing || IsBusy) return;
        ErrorMessage = null;

        try
        {
            IsSyncing = true;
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
        if (IsBusy) return;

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
