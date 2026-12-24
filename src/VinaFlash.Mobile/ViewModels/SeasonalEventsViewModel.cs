using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class EventTaskRowViewModel
{
    public EventTaskDto Model { get; }
    public string CurrencyEmoji { get; }
    public Guid TaskId => Model.TaskId;
    public string Title => Model.Title;
    public string Description => Model.Description;
    public string ProgressText => $"{Model.CurrentValue}/{Model.TargetValue}";
    public double ProgressRatio => Model.TargetValue <= 0 ? 0 : Math.Clamp((double)Model.CurrentValue / Model.TargetValue, 0, 1);
    public string RewardText => $"Thưởng: +{Model.CurrencyReward} {CurrencyEmoji}";
    public bool CanClaim => Model.IsCompleted && !Model.IsClaimed;
    public string StatusLabel => Model.IsClaimed ? "Đã nhận ✓" : (Model.IsCompleted ? "Sẵn sàng nhận" : "Đang làm");

    public EventTaskRowViewModel(EventTaskDto model, string currencyEmoji)
    {
        Model = model;
        CurrencyEmoji = currencyEmoji;
    }
}

public sealed class EventTierRowViewModel
{
    public EventRewardTierDto Model { get; }
    public string CurrencyEmoji { get; }
    public int TierOrder => Model.TierOrder;
    public string Title => Model.Title;
    public string RequirementText => $"Mốc yêu cầu: {Model.RequiredCurrency} {CurrencyEmoji}";
    public string RewardText => Model.RewardKind switch
    {
        EventRewardKind.Coins => $"Thưởng: +{Model.RewardAmount} Xu",
        EventRewardKind.Gems => $"Thưởng: +{Model.RewardAmount} Kim cương 💎",
        _ => $"Thưởng vật phẩm x{Model.RewardAmount}"
    };
    public bool CanClaim => Model.IsUnlocked && !Model.IsClaimed;
    public string StatusLabel => Model.IsClaimed ? "Đã nhận mốc ✓" : (Model.IsUnlocked ? "Đã mở khóa!" : "Chưa đạt mốc");

    public EventTierRowViewModel(EventRewardTierDto model, string currencyEmoji)
    {
        Model = model;
        CurrencyEmoji = currencyEmoji;
    }
}

public sealed class EventShopRowViewModel
{
    public EventShopItemDto Model { get; }
    public string CurrencyEmoji { get; }
    public string CurrencyName { get; }
    public Guid ShopItemId => Model.ShopItemId;
    public string Name => Model.Name;
    public string Description => Model.Description;
    public string CostText => $"Đổi bằng {Model.CostEventCurrency} {CurrencyEmoji} {CurrencyName}";
    public string LimitText => Model.MaxPurchasesPerUser.HasValue
        ? $"Đã đổi: {Model.PurchasedCount}/{Model.MaxPurchasesPerUser.Value}"
        : $"Đã đổi: {Model.PurchasedCount}";
    public bool CanPurchase => Model.CanPurchase;

    public EventShopRowViewModel(EventShopItemDto model, string currencyEmoji, string currencyName)
    {
        Model = model;
        CurrencyEmoji = currencyEmoji;
        CurrencyName = currencyName;
    }
}

public partial class SeasonalEventsViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly IRewardQueue _rewardQueue;
    private readonly IVfDialogService _dialogService;

    [ObservableProperty]
    private string _activeTab = "Tasks";

    [ObservableProperty]
    private string _statusMessage = string.Empty;

    [ObservableProperty]
    private SeasonalThemeConfigDto _activeTheme = SeasonalThemeConfigDto.OfflineFallback;

    [ObservableProperty]
    private SeasonalEventSummaryDto? _selectedEvent;

    public ObservableCollection<SeasonalEventSummaryDto> ActiveEvents { get; } = new();
    public ObservableCollection<EventTaskRowViewModel> Tasks { get; } = new();
    public ObservableCollection<EventTierRowViewModel> RewardTiers { get; } = new();
    public ObservableCollection<EventShopRowViewModel> ShopItems { get; } = new();

    public bool IsTasksTab => ActiveTab == "Tasks";
    public bool IsTiersTab => ActiveTab == "Tiers";
    public bool IsShopTab => ActiveTab == "Shop";

    public ComponentTone TasksTabTone => IsTasksTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone TiersTabTone => IsTiersTab ? ComponentTone.Accent : ComponentTone.Neutral;
    public ComponentTone ShopTabTone => IsShopTab ? ComponentTone.Accent : ComponentTone.Neutral;

    public bool HasActiveEvent => SelectedEvent is not null;
    public bool HasNoActiveEvents => !IsBusy && ActiveEvents.Count == 0;
    public bool HasMultipleEvents => ActiveEvents.Count > 1;

    public string BannerTitle => ActiveTheme.BannerTitle;
    public string BannerSubtitle => ActiveTheme.BannerSubtitle;
    public string MascotHatLabel => FormatMascotHat(ActiveTheme.MascotHatKey);

    public Color BannerSurfaceColor => ParseThemeColor(
        IsDarkTheme ? ActiveTheme.SurfaceTintHexDark : ActiveTheme.SurfaceTintHexLight,
        IsDarkTheme ? ThemeTokenHelper.Get("EventDefaultDark") : ThemeTokenHelper.Get("EventDefaultLight"));

    public Color BannerAccentColor => ParseThemeColor(
        IsDarkTheme ? ActiveTheme.AccentHexDark : ActiveTheme.AccentHexLight,
        IsDarkTheme ? ThemeTokenHelper.Get("EventAccentDark") : ThemeTokenHelper.Get("EventAccentLight"));

    public string CurrencyBalanceText => SelectedEvent is not null
        ? $"{SelectedEvent.CurrencyEmoji} Hiện có: {SelectedEvent.CurrentCurrencyBalance} {SelectedEvent.CurrencyName}  •  Tích lũy mốc: {SelectedEvent.EarnedCurrencyTotal}"
        : string.Empty;

    public string TimeRemainingText => SelectedEvent is not null
        ? FormatTimeRemaining(SelectedEvent.EndsAtUtc)
        : string.Empty;

    private static bool IsDarkTheme =>
        Microsoft.Maui.Controls.Application.Current?.RequestedTheme == AppTheme.Dark;

    public SeasonalEventsViewModel(
        IApiClient apiClient,
        ILocalWalletRepository walletRepository,
        IRewardQueue rewardQueue,
        IVfDialogService dialogService)
    {
        _apiClient = apiClient;
        _walletRepository = walletRepository;
        _rewardQueue = rewardQueue;
        _dialogService = dialogService;
        Title = "Sự kiện theo mùa";
    }

    partial void OnActiveTabChanged(string value)
    {
        OnPropertyChanged(nameof(IsTasksTab));
        OnPropertyChanged(nameof(IsTiersTab));
        OnPropertyChanged(nameof(IsShopTab));
        OnPropertyChanged(nameof(TasksTabTone));
        OnPropertyChanged(nameof(TiersTabTone));
        OnPropertyChanged(nameof(ShopTabTone));
    }

    partial void OnActiveThemeChanged(SeasonalThemeConfigDto value)
    {
        OnPropertyChanged(nameof(BannerTitle));
        OnPropertyChanged(nameof(BannerSubtitle));
        OnPropertyChanged(nameof(MascotHatLabel));
        OnPropertyChanged(nameof(BannerSurfaceColor));
        OnPropertyChanged(nameof(BannerAccentColor));
    }

    partial void OnSelectedEventChanged(SeasonalEventSummaryDto? value)
    {
        OnPropertyChanged(nameof(HasActiveEvent));
        OnPropertyChanged(nameof(CurrencyBalanceText));
        OnPropertyChanged(nameof(TimeRemainingText));
        if (value is not null)
        {
            ActiveTheme = value.Theme;
        }
    }

    [RelayCommand]
    private void SelectTab(string tab) => ActiveTab = tab;

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;

        try
        {
            IsBusy = true;
            ErrorMessage = null;

            var res = await _apiClient.GetActiveSeasonalEventsAsync();
            if (!res.IsSuccess || res.Value is null)
            {
                ActiveTheme = SeasonalThemeConfigDto.OfflineFallback;
                ActiveEvents.Clear();
                SelectedEvent = null;
                ErrorMessage = res.ErrorCode switch
                {
                    "NOT_AUTHENTICATED" => "Vui lòng đăng nhập để tham gia Sự kiện theo mùa.",
                    "NETWORK_ERROR" => "Đang dùng giao diện dự phòng ngoại tuyến. Kết nối mạng để cập nhật sự kiện mới nhất.",
                    _ => res.ErrorMessage ?? "Không tải được sự kiện theo mùa."
                };
                return;
            }

            ActiveTheme = res.Value.PrimaryTheme;
            ActiveEvents.Clear();
            foreach (var ev in res.Value.ActiveEvents)
            {
                ActiveEvents.Add(ev);
            }

            if (ActiveEvents.Count == 0)
            {
                SelectedEvent = null;
                Tasks.Clear();
                RewardTiers.Clear();
                ShopItems.Clear();
                return;
            }

            var target = SelectedEvent is not null
                ? ActiveEvents.FirstOrDefault(e => e.EventId == SelectedEvent.EventId) ?? ActiveEvents[0]
                : ActiveEvents[0];

            await LoadDetailInternalAsync(target.EventId);
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasNoActiveEvents));
            OnPropertyChanged(nameof(HasMultipleEvents));
        }
    }

    [RelayCommand]
    private async Task SelectEventAsync(SeasonalEventSummaryDto? ev)
    {
        if (ev is null || IsBusy) return;
        try
        {
            IsBusy = true;
            await LoadDetailInternalAsync(ev.EventId);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task LoadDetailInternalAsync(Guid eventId)
    {
        var detailRes = await _apiClient.GetSeasonalEventDetailAsync(eventId);
        if (!detailRes.IsSuccess || detailRes.Value is null)
        {
            ErrorMessage = detailRes.ErrorMessage ?? "Không tải được chi tiết sự kiện.";
            return;
        }

        var d = detailRes.Value;
        SelectedEvent = d.Summary;

        Tasks.Clear();
        foreach (var t in d.Tasks) Tasks.Add(new EventTaskRowViewModel(t, d.Summary.CurrencyEmoji));

        RewardTiers.Clear();
        foreach (var tier in d.RewardTiers) RewardTiers.Add(new EventTierRowViewModel(tier, d.Summary.CurrencyEmoji));

        ShopItems.Clear();
        foreach (var item in d.ShopItems) ShopItems.Add(new EventShopRowViewModel(item, d.Summary.CurrencyEmoji, d.Summary.CurrencyName));
    }

    [RelayCommand]
    private async Task ClaimTaskAsync(EventTaskRowViewModel? row)
    {
        if (row is null || SelectedEvent is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.ClaimEventTaskAsync(SelectedEvent.EventId, row.TaskId);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng nhiệm vụ.";
            return;
        }

        if (!res.Value.IsAlreadyClaimed)
        {
            await _rewardQueue.EnqueueAsync(new RewardEvent
            {
                Type = RewardEventType.EventReward,
                Title = res.Value.Title,
                Subtitle = $"+{res.Value.EventCurrencyAwarded} {SelectedEvent.CurrencyEmoji} {SelectedEvent.CurrencyName}!",
                Amount = res.Value.EventCurrencyAwarded,
                IconKey = "event_star",
                Priority = RewardEvent.GetDefaultPriority(RewardEventType.EventReward)
            });
        }

        StatusMessage = $"Đã nhận +{res.Value.EventCurrencyAwarded} {SelectedEvent.CurrencyEmoji}!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task ClaimTierAsync(EventTierRowViewModel? row)
    {
        if (row is null || SelectedEvent is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        var res = await _apiClient.ClaimEventTierAsync(SelectedEvent.EventId, row.TierOrder);
        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể nhận thưởng mốc.";
            return;
        }

        await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

        if (!res.Value.IsAlreadyClaimed)
        {
            string sub = res.Value.GemsAwarded > 0
                ? $"+{res.Value.GemsAwarded} Kim cương 💎 từ sự kiện {SelectedEvent.Name}!"
                : $"+{res.Value.CoinsAwarded} Xu từ sự kiện {SelectedEvent.Name}!";

            await _rewardQueue.EnqueueAsync(new RewardEvent
            {
                Type = RewardEventType.EventReward,
                Title = res.Value.Title,
                Subtitle = sub,
                Amount = Math.Max(res.Value.CoinsAwarded, res.Value.GemsAwarded),
                IconKey = "event_trophy",
                Priority = RewardEvent.GetDefaultPriority(RewardEventType.EventReward)
            });
        }

        StatusMessage = $"Đã nhận thưởng {row.Title}!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task PurchaseShopItemAsync(EventShopRowViewModel? row)
    {
        if (row is null || SelectedEvent is null || IsBusy) return;
        ErrorMessage = null;
        StatusMessage = string.Empty;

        bool confirm = await _dialogService.ConfirmAsync(
            "Xác nhận đổi quà sự kiện",
            $"Dùng {row.Model.CostEventCurrency} {SelectedEvent.CurrencyEmoji} {SelectedEvent.CurrencyName} để đổi \"{row.Name}\"?",
            confirmText: "Đổi ngay",
            cancelText: "Hủy");
        if (!confirm) return;

        // Giữ khóa tới khi máy chủ trả lời dứt khoát, để bấm lại sau khi mất mạng không bị trừ hai lần
        string keyName = $"event_buy_key_{(await IPlatformApplication.Current!.Services.GetRequiredService<ITokenStorageService>().GetCachedUserAsync())?.Id:N}_{row.ShopItemId:N}";
        string key = Preferences.Default.Get(keyName, string.Empty);
        if (key.Length == 0)
        {
            key = $"evbuy_{Guid.NewGuid():N}";
            Preferences.Default.Set(keyName, key);
        }

        var res = await _apiClient.PurchaseEventShopItemAsync(
            SelectedEvent.EventId,
            new PurchaseEventShopItemRequest(row.ShopItemId, key));

        bool unknown = res.ErrorCode == "NETWORK_ERROR" || res.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
        if (res.IsSuccess || !unknown) Preferences.Default.Remove(keyName);

        if (!res.IsSuccess || res.Value is null)
        {
            ErrorMessage = res.ErrorMessage ?? "Không thể đổi vật phẩm sự kiện.";
            return;
        }

        await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

        await _rewardQueue.EnqueueAsync(new RewardEvent
        {
            Type = RewardEventType.EventReward,
            Title = $"Đã đổi: {res.Value.ItemName}",
            Subtitle = "Phần thưởng sự kiện đã được lưu vĩnh viễn vào tài khoản của bạn!",
            Amount = Math.Max(1, Math.Max(res.Value.CoinsAwarded, res.Value.GemsAwarded)),
            IconKey = "gift_box",
            Priority = RewardEvent.GetDefaultPriority(RewardEventType.EventReward)
        });

        StatusMessage = $"Đổi thành công \"{res.Value.ItemName}\"!";
        await LoadAsync();
    }

    [RelayCommand]
    private async Task GoBackAsync() => await Shell.Current.GoToAsync("..");

    private static Color ParseThemeColor(string? hex, Color fallback)
    {
        try
        {
            return string.IsNullOrWhiteSpace(hex) ? fallback : Color.FromArgb(hex);
        }
        catch
        {
            return fallback;
        }
    }

    private static string FormatMascotHat(string key) => key switch
    {
        "santa_hat" => "🎅 Mascot đội Mũ Giáng sinh",
        "tet_non_la" => "🎋 Mascot đội Nón lá Du xuân",
        "lantern_crown" => "🏮 Mascot rước Đèn Trung thu",
        "witch_hat" => "🎃 Mascot đội Mũ Halloween",
        _ => "🌟 Giao diện VinaFlash"
    };

    private static string FormatTimeRemaining(DateTime endsAtUtc)
    {
        var utc = endsAtUtc.Kind == DateTimeKind.Local
            ? endsAtUtc.ToUniversalTime()
            : DateTime.SpecifyKind(endsAtUtc, DateTimeKind.Utc);
        var remain = utc - DateTime.UtcNow;
        if (remain <= TimeSpan.Zero) return "Sự kiện đã kết thúc";
        if (remain.TotalDays >= 1) return $"Còn {(int)remain.TotalDays} ngày {remain.Hours} giờ";
        return $"Còn {(int)remain.TotalHours} giờ {remain.Minutes} phút";
    }
}
