using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Common;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public partial class NotificationSettingsViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly IDailyReminderService _reminderService;
    private readonly IAppPreferencesService _appPreferences;

    [ObservableProperty]
    private string _activeTab = "Settings";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private bool _dailyReminderEnabled = true;

    [ObservableProperty]
    private string _dailyReminderTimeLocal = "20:00";

    [ObservableProperty]
    private bool _streakAtRiskEnabled = true;

    [ObservableProperty]
    private bool _friendSocialEnabled = true;

    [ObservableProperty]
    private bool _seasonalEventsEnabled = true;

    [ObservableProperty]
    private bool _leagueResultsEnabled = true;

    [ObservableProperty]
    private bool _quietHoursEnabled = true;

    [ObservableProperty]
    private string _quietHoursStartLocal = "22:00";

    [ObservableProperty]
    private string _quietHoursEndLocal = "07:00";

    [ObservableProperty]
    private int _maxNotificationsPerDay = 3;

    public ObservableCollection<NotificationHistoryItemDto> History { get; } = new();

    public bool IsSettingsTab => ActiveTab == "Settings";
    public bool IsHistoryTab => ActiveTab == "History";
    public bool HasNoHistory => !IsBusy && History.Count == 0;

    public ComponentTone SettingsTabTone => IsSettingsTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone HistoryTabTone => IsHistoryTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public ComponentTone Cap1Tone => MaxNotificationsPerDay == 1 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Cap2Tone => MaxNotificationsPerDay == 2 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Cap3Tone => MaxNotificationsPerDay == 3 ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone Cap5Tone => MaxNotificationsPerDay == 5 ? ComponentTone.Accent : ComponentTone.Neutral;

    public NotificationSettingsViewModel(
        IApiClient apiClient,
        IDailyReminderService reminderService,
        IAppPreferencesService appPreferences)
    {
        _apiClient = apiClient;
        _reminderService = reminderService;
        _appPreferences = appPreferences;
        Title = AppStrings.ThongBaoTuongTac;
    }

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsSettingsTab));
        OnPropertyChanged(nameof(IsHistoryTab));
        OnPropertyChanged(nameof(SettingsTabTone));
        OnPropertyChanged(nameof(HistoryTabTone));
    }

    partial void OnMaxNotificationsPerDayChanged(int value)
    {
        OnPropertyChanged(nameof(Cap1Tone));
        OnPropertyChanged(nameof(Cap2Tone));
        OnPropertyChanged(nameof(Cap3Tone));
        OnPropertyChanged(nameof(Cap5Tone));
    }

    [RelayCommand]
    private async Task SelectTab(string tab)
    {
        ActiveTab = tab;
        // Mở hộp thư là đã đọc; chấm "mới" vẫn giữ tới lần tải sau để người dùng thấy cái nào mới
        if (tab == "History" && History.Any(h => !h.IsRead)) await _apiClient.MarkNotificationsReadAsync();
    }

    [RelayCommand]
    private static async Task OpenAsync(NotificationHistoryItemDto item) =>
        await Shell.Current.GoToAsync(ReminderSchedule.RouteOf(item.Category));

    [RelayCommand]
    private void SelectDailyCap(string capText)
    {
        if (int.TryParse(capText, out int cap)) MaxNotificationsPerDay = cap;
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            DailyReminderEnabled = _appPreferences.DailyReminderEnabled;
            DailyReminderTimeLocal = _appPreferences.DailyReminderTime;

            var prefTask = _apiClient.GetNotificationPreferencesAsync();
            var histTask = _apiClient.GetNotificationHistoryAsync(30);
            await Task.WhenAll(prefTask, histTask);

            if (prefTask.Result.IsSuccess && prefTask.Result.Value is not null)
            {
                var p = prefTask.Result.Value;
                StreakAtRiskEnabled = p.StreakAtRiskEnabled;
                FriendSocialEnabled = p.FriendSocialEnabled;
                SeasonalEventsEnabled = p.SeasonalEventsEnabled;
                Reminders.SetEventsEnabled(p.SeasonalEventsEnabled);
                Reminders.SetStreakEnabled(p.StreakAtRiskEnabled);
                LeagueResultsEnabled = p.LeagueResultsEnabled;
                QuietHoursEnabled = p.QuietHoursEnabled;
                QuietHoursStartLocal = p.QuietHoursStartLocal;
                QuietHoursEndLocal = p.QuietHoursEndLocal;
                MaxNotificationsPerDay = p.MaxNotificationsPerDay;
            }
            else
            {
                // Chưa đăng nhập không phải là mất mạng; nhắc học trên máy vẫn dùng được nên không cần báo gì
                ErrorMessage = prefTask.Result.ErrorCode == "NOT_AUTHENTICATED" ? string.Empty : AppStrings.DangKhongCoMangNhacHoc;
            }

            History.Clear();
            if (histTask.Result.IsSuccess && histTask.Result.Value is not null)
            {
                foreach (var h in histTask.Result.Value) History.Add(h);
            }
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasNoHistory));
        }
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        if (IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        try
        {
            IsBusy = true;

            // 1. Cập nhật lịch nhắc cục bộ trên máy (hoạt động cả offline)
            var (granted, localMsg) = await _reminderService.ConfigureDailyReminderAsync(DailyReminderEnabled, DailyReminderTimeLocal);
            _appPreferences.DailyReminderEnabled = granted && DailyReminderEnabled;
            _appPreferences.DailyReminderTime = DailyReminderTimeLocal;
            Reminders.SetEventsEnabled(SeasonalEventsEnabled);
            Reminders.SetStreakEnabled(StreakAtRiskEnabled);

            // 2. Đồng bộ tùy chọn lên Server (giờ yên tĩnh, trần ngày, từng loại Push)
            var res = await _apiClient.UpdateNotificationPreferencesAsync(new NotificationPreferenceDto(
                DailyReminderEnabled,
                DailyReminderTimeLocal,
                StreakAtRiskEnabled,
                FriendSocialEnabled,
                SeasonalEventsEnabled,
                LeagueResultsEnabled,
                QuietHoursEnabled,
                QuietHoursStartLocal,
                QuietHoursEndLocal,
                MaxNotificationsPerDay,
                "Asia/Ho_Chi_Minh"));

            StatusMessage = res.IsSuccess
                ? string.Format(AppStrings.DaLuuCaiDatThongBaoFormat, localMsg)
                : string.Format(AppStrings.DaLuuNhacHocTrenMayFormat, localMsg, res.UserMessage(AppStrings.ChuaDongBoDuocBanThu));
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");
}
