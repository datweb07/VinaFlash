using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services;

namespace VinaFlash.Mobile.ViewModels;

public sealed class ShopItemCardViewModel
{
    public ShopItemDto Item { get; }
    public Guid Id => Item.Id;
    public string Name => Item.Name;
    public string Description => Item.Description;
    public string PriceLabel => Item.Currency == CurrencyType.Coin
        ? $"{Item.Price} Xu"
        : $"{Item.Price} Kim cương";
    public string OwnedLabel => Item.MaxOwnedQuantity.HasValue
        ? $"Đang có: {Item.OwnedQuantity}/{Item.MaxOwnedQuantity.Value}"
        : (Item.OwnedQuantity > 0 ? $"Đang có: {Item.OwnedQuantity}" : "Chưa sở hữu");
    public string CategoryBadge => Item.Category switch
    {
        ShopItemCategory.StreakFreeze => "BẢO VỆ CHUỖI",
        ShopItemCategory.XpBoost => "TĂNG TỐC XP",
        ShopItemCategory.AvatarPart => "PHỤ KIỆN",
        ShopItemCategory.Frame => "KHUNG ĐẠI DIỆN",
        ShopItemCategory.Title => "DANH HIỆU",
        ShopItemCategory.EventItem => "SỰ KIỆN",
        _ => "VẬT PHẨM"
    };
    public bool CanPurchase => Item.CanPurchase;
    public string ActionText => Item.CanPurchase
        ? $"MUA · {PriceLabel.ToUpperInvariant()}"
        : (Item.UnavailableReason ?? "ĐÃ ĐẠT GIỚI HẠN").ToUpperInvariant();
    public ComponentTone ButtonTone => Item.Currency == CurrencyType.Gem
        ? ComponentTone.Accent
        : ComponentTone.Success;

    public ShopItemCardViewModel(ShopItemDto item)
    {
        Item = item;
    }
}

public sealed partial class ShopViewModel : BaseViewModel
{
    private readonly IApiClient _apiClient;
    private readonly ILocalWalletRepository _walletRepository;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IVfDialogService _dialogService;
    private readonly IRewardQueue _rewardQueue;

    [ObservableProperty]
    private int _coins;

    [ObservableProperty]
    private int _gems;

    [ObservableProperty]
    private int _streakFreezeCount;

    [ObservableProperty]
    private string _dailyCapText = "0/120 xu hôm nay";

    [ObservableProperty]
    private bool _isOfflineOrUnauthenticated;

    [ObservableProperty]
    private string _offlineNotice = string.Empty;

    [ObservableProperty]
    private bool _isEmpty;

    [ObservableProperty]
    private bool _isPurchasing;

    public bool HasItems => !IsBusy && !IsOfflineOrUnauthenticated && !IsEmpty && ShopItems.Count > 0;

    public ObservableCollection<ShopItemCardViewModel> ShopItems { get; } = new();

    public ShopViewModel(
        IApiClient apiClient,
        ILocalWalletRepository walletRepository,
        ITokenStorageService tokenStorage,
        IVfDialogService dialogService,
        IRewardQueue rewardQueue)
    {
        _apiClient = apiClient;
        _walletRepository = walletRepository;
        _tokenStorage = tokenStorage;
        _dialogService = dialogService;
        _rewardQueue = rewardQueue;
        Title = "Cửa hàng";
    }

    [RelayCommand]
    public async Task LoadAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        ErrorMessage = null;
        IsOfflineOrUnauthenticated = false;
        IsEmpty = false;
        OnPropertyChanged(nameof(HasItems));

        try
        {
            // 1. Luôn nạp số dư cache SQLite ngay lập tức (Offline-First)
            var cached = await _walletRepository.GetCachedWalletAsync();
            ApplyWallet(cached);

            var token = await _tokenStorage.GetAccessTokenAsync();
            if (string.IsNullOrWhiteSpace(token))
            {
                IsOfflineOrUnauthenticated = true;
                OfflineNotice = "Hãy đăng nhập ở tab Hồ sơ để mở khóa Cửa hàng và đồng bộ số dư Xu / Kim cương.";
                ShopItems.Clear();
                return;
            }

            // 2. Tải ví chính thức + danh mục Shop từ Server
            var walletTask = _apiClient.GetWalletAsync();
            var shopTask = _apiClient.GetShopCatalogAsync();
            await Task.WhenAll(walletTask, shopTask);

            var walletRes = walletTask.Result;
            var shopRes = shopTask.Result;

            if (walletRes.IsSuccess && walletRes.Value is not null)
            {
                ApplyWallet(walletRes.Value);
                await _walletRepository.SaveSnapshotAsync(walletRes.Value);
            }

            if (!shopRes.IsSuccess || shopRes.Value is null)
            {
                if (shopRes.ErrorCode == "NETWORK_ERROR")
                {
                    IsOfflineOrUnauthenticated = true;
                    OfflineNotice = "Đang ngoại tuyến. Bạn vẫn có thể học bài đã tải; kết nối mạng để mua vật phẩm tại Cửa hàng.";
                }
                else
                {
                    ErrorMessage = shopRes.ErrorMessage ?? "Không thể tải danh mục Cửa hàng.";
                }

                ShopItems.Clear();
                return;
            }

            ShopItems.Clear();
            foreach (var item in shopRes.Value)
            {
                ShopItems.Add(new ShopItemCardViewModel(item));
            }

            IsEmpty = ShopItems.Count == 0;
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi tải Cửa hàng: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(HasItems));
        }
    }

    [RelayCommand]
    private async Task PurchaseItemAsync(ShopItemCardViewModel? card)
    {
        if (card is null || IsPurchasing || !card.CanPurchase) return;

        var item = card.Item;
        string currencyLabel = item.Currency == CurrencyType.Coin ? "xu" : "kim cương";
        int currentBalance = item.Currency == CurrencyType.Coin ? Coins : Gems;

        if (currentBalance < item.Price)
        {
            await _dialogService.AlertAsync(
                title: "Chưa đủ số dư",
                message: $"Bạn cần {item.Price} {currencyLabel} để mua \"{item.Name}\", hiện đang có {currentBalance} {currencyLabel}.",
                okText: "Đã hiểu");
            return;
        }

        int balanceAfter = currentBalance - item.Price;
        bool confirmed = await _dialogService.ConfirmAsync(
            title: "Xác nhận mua vật phẩm",
            message: $"Mua \"{item.Name}\" với giá {item.Price} {currencyLabel}?\nSố dư còn lại sau khi mua: {balanceAfter} {currencyLabel}.",
            confirmText: "Mua ngay",
            cancelText: "Để sau");

        if (!confirmed) return;

        IsPurchasing = true;
        ErrorMessage = null;

        try
        {
            // Client tự sinh IdempotencyKey duy nhất cho mỗi lượt xác nhận mua
            var idempotencyKey = Guid.NewGuid();
            var res = await _apiClient.PurchaseShopItemAsync(new PurchaseShopItemRequest(
                ShopItemId: item.Id,
                Quantity: 1,
                IdempotencyKey: idempotencyKey));

            if (!res.IsSuccess || res.Value is null)
            {
                ErrorMessage = res.ErrorMessage ?? "Không thể hoàn tất giao dịch.";
                return;
            }

            ApplyWallet(res.Value.Wallet);
            await _walletRepository.SaveSnapshotAsync(res.Value.Wallet);

            // Cập nhật lại card trong danh sách
            int idx = ShopItems.IndexOf(card);
            if (idx >= 0)
            {
                ShopItems[idx] = new ShopItemCardViewModel(res.Value.Item);
            }

            // Phát hiệu ứng ăn mừng nhận vật phẩm (GĐ1)
            await _rewardQueue.EnqueueAsync(RewardEvent.ItemReceived(
                itemCode: item.Code,
                itemName: item.Name,
                quantity: res.Value.QuantityPurchased,
                iconKey: item.IconKey));
        }
        catch (Exception ex)
        {
            ErrorMessage = $"Lỗi giao dịch: {ex.Message}";
        }
        finally
        {
            IsPurchasing = false;
        }
    }

    [RelayCommand]
    private async Task GoBackAsync()
    {
        await Shell.Current.GoToAsync("..");
    }

    private void ApplyWallet(WalletDto wallet)
    {
        Coins = wallet.Coins;
        Gems = wallet.Gems;
        StreakFreezeCount = wallet.StreakFreezeCount;
        DailyCapText = $"Đã kiếm hôm nay: {wallet.CoinsEarnedToday}/{wallet.DailyCoinEarnCap} xu";
    }
}
