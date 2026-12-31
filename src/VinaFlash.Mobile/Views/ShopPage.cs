using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Resources.Strings;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views;

public sealed record ShopData(WalletDto Wallet, List<ShopItemDto> Items, AvatarConfigDto? Avatar, bool CanTopUp = false);

/// <summary>Cửa hàng theo nhóm. Khóa chống trùng được giữ lại cho tới khi máy chủ trả lời dứt khoát.</summary>
public sealed class ShopPage : VfDataPage<ShopData>
{
    private static readonly (string Title, ShopItemCategory[] Categories)[] Groups =
    [
        (AppStrings.ChuoiNgay, [ShopItemCategory.StreakFreeze]),
        (AppStrings.TangToc, [ShopItemCategory.XpBoost]),
        (AppStrings.TrangPhuc, [ShopItemCategory.AvatarPart, ShopItemCategory.Frame, ShopItemCategory.Title, ShopItemCategory.EventItem]),
        (AppStrings.QuaTang, [ShopItemCategory.Gift])
    ];

    // Mã vật phẩm trong cửa hàng -> mã mũ / khung mà hình nhân vật vẽ được
    private static readonly Dictionary<string, (string? Hat, string? Frame)> Previews = new()
    {
        ["avatar_conical_hat"] = ("hat_conical_vn", null),
        ["frame_golden_lotus"] = (null, "frame_golden_lotus")
    };

    private bool _buying;

    public ShopPage() : base(AppStrings.CuaHang, back: true)
    {
    }

    protected override (string Title, string Text, IEnumerable<View> Peek, FlashyMood Mood) Guest => (AppStrings.KhachCuaHang, AppStrings.KhachCuaHang2, GuestPeek.Shop(), FlashyMood.Shop);

    protected override string CacheName => "shop";

    protected override PageShape Shape => PageShape.Shop;

    protected override async Task<Result<ShopData>> FetchAsync()
    {
        var catalog = await Api.GetShopCatalogAsync();
        if (!catalog.IsSuccess || catalog.Value is null)
        {
            return Result<ShopData>.Failure(catalog.ErrorCode ?? "ERROR", catalog.UserMessage(AppStrings.KhongTaiDuocCuaHang));
        }

        var wallet = await Api.GetWalletAsync();
        if (!wallet.IsSuccess || wallet.Value is null)
        {
            return Result<ShopData>.Failure(wallet.ErrorCode ?? "ERROR", wallet.UserMessage(AppStrings.KhongTaiDuocSoDu));
        }

        await Service<ILocalWalletRepository>().SaveSnapshotAsync(wallet.Value);
        var (wardrobeTask, topUpTask) = (Api.GetAvatarWardrobeAsync(), Api.GetTopUpCatalogAsync());
        await Task.WhenAll(wardrobeTask, topUpTask);
        var wardrobe = wardrobeTask.Result;
        // Máy chủ cũ chưa có phần nạp, hoặc chủ app chưa bật: không hiện lối vào
        bool canTopUp = topUpTask.Result.Value?.Enabled == true;
        return Result<ShopData>.Success(new ShopData(wallet.Value, [.. catalog.Value], wardrobe.Value?.Equipped, canTopUp));
    }

    protected override IReadOnlyList<Func<View>> Rows(ShopData data)
    {
        var rows = new List<Func<View>>();
        if (data.Items.Count == 0) return rows;

        rows.Add(() => Balance(data.Wallet));
        if (data.CanTopUp && ThisDevice.MaySell) rows.Add(() => Action(AppStrings.NapKimCuong, () => AppShell.Main.GoToAsync("topup"), ComponentTone.Accent));

        foreach (var (title, categories) in Groups)
        {
            var items = data.Items.Where(i => categories.Contains(i.Category)).ToList();
            if (items.Count == 0) continue;
            rows.Add(() => Styled(title, "VfHeading"));
            foreach (var item in items) rows.Add(() => ItemCard(data, item));
        }

        return rows;
    }

    private static View Balance(WalletDto wallet)
    {
        var row = new HorizontalStackLayout
        {
            Spacing = 8,
            Children =
            {
                Picture(VfIcons.Coin, 28), Styled(wallet.Coins.ToString(), "VfHeading"),
                Picture(VfIcons.Gem, 28), Styled(wallet.Gems.ToString(), "VfHeading")
            }
        };
        ((View)row[1]).VerticalOptions = ((View)row[3]).VerticalOptions = LayoutOptions.Center;
        ((View)row[2]).Margin = new Thickness(12, 0, 0, 0);
        SemanticProperties.SetDescription(row, string.Format(AppStrings.XuKimCuongFormat2, wallet.Coins, wallet.Gems));
        return row;
    }

    private View ItemCard(ShopData data, ShopItemDto item)
    {
        // Trang phục hiện ngay trên nhân vật của tôi; món khác dùng biểu tượng của nó
        bool worn = Previews.TryGetValue(item.Code, out var look);
        var me = data.Avatar ?? Service<MyAvatar>().Current ?? AvatarDefaults.For(item.Code);
        View art = worn
            ? new Components.Avatar.AvatarView(me with { HatCode = look.Hat ?? me.HatCode, FrameCode = look.Frame ?? me.FrameCode }, 72)
            : Picture(item.Category switch
        {
            ShopItemCategory.StreakFreeze => VfIcons.StreakFreeze,
            ShopItemCategory.XpBoost => VfIcons.Xp,
            ShopItemCategory.Gift => VfIcons.Gift,
            ShopItemCategory.Title => VfIcons.ProfileTitle,
            ShopItemCategory.Frame => VfIcons.AvatarFrame,
            _ => VfIcons.Outfit
        }, 48);
        string unit = item.Currency == CurrencyType.Coin ? "xu" : AppStrings.KimCuong2;
        int balance = item.Currency == CurrencyType.Coin ? data.Wallet.Coins : data.Wallet.Gems;

        bool owned = item.MaxOwnedQuantity == 1 && item.OwnedQuantity >= 1;
        bool full = item.MaxOwnedQuantity is { } max && item.OwnedQuantity >= max;
        string status = owned
            ? AppStrings.DaSoHuu
            : item.MaxOwnedQuantity is { } limit
                ? string.Format(AppStrings.DangCoFormat, item.OwnedQuantity, limit)
                : item.OwnedQuantity > 0 ? string.Format(AppStrings.DangCoFormat2, item.OwnedQuantity) : string.Empty;
        if (!full && balance < item.Price) status = string.Format(AppStrings.CanThemFormat, status, ((status.Length > 0 ? " · " : "")), item.Price - balance, unit);

        var text = Column(Styled(item.Name, "VfHeading"), Styled(item.Description, "VfCaption"));
        var views = new List<View> { Line(art, text) };
        if (status.Length > 0) views.Add(Styled(status, "VfLabel"));
        if (!owned)
        {
            views.Add(Action($"{item.Price} {unit}", () => BuyAsync(data, item),
                item.Currency == CurrencyType.Gem ? ComponentTone.Accent : ComponentTone.Success,
                item.CanPurchase && balance >= item.Price));
        }

        if (data.Avatar is { } avatar && Previews.TryGetValue(item.Code, out var preview))
        {
            views.Add(Action(AppStrings.XemThu, () => PreviewAsync(avatar, item.Name, preview), ComponentTone.Neutral));
        }

        return Card([.. views]);
    }

    private async Task PreviewAsync(AvatarConfigDto avatar, string name, (string? Hat, string? Frame) preview)
    {
        var dressed = avatar with { HatCode = preview.Hat ?? avatar.HatCode, FrameCode = preview.Frame ?? avatar.FrameCode };
        var view = new Components.Avatar.AvatarView(dressed, 240, alive: true) { HorizontalOptions = LayoutOptions.Center };
        Service<ISoundEffectService>().Play(SoundEffect.DressUp);
        var overlays = Service<IVfOverlayService>();
        await overlays.SheetAsync(name, AppStrings.XemThuTrenNhanVatCua, new VerticalStackLayout
        {
            Spacing = 12,
            Children = { view, Action(AppStrings.Dong2, overlays.CloseSheetAsync) }
        });
    }

    private async Task BuyAsync(ShopData data, ShopItemDto item)
    {
        if (_buying) return;
        _buying = true;
        try
        {
            string unit = item.Currency == CurrencyType.Coin ? "xu" : AppStrings.KimCuong2;
            if (!await Dialogs.ConfirmAsync(AppStrings.XacNhanMua, string.Format(AppStrings.MuaVoiGiaFormat, item.Name, item.Price, unit), "Mua ngay", AppStrings.Later))
            {
                return;
            }

            // Mất mạng giữa chừng thì không biết đã trừ tiền chưa: lần thử lại phải dùng đúng khóa cũ
            var user = await Service<ITokenStorageService>().GetCachedUserAsync();
            string keyName = $"shop_key_{user?.Id:N}_{item.Id:N}";
            if (!Guid.TryParse(Preferences.Default.Get(keyName, string.Empty), out var key))
            {
                key = Guid.NewGuid();
                Preferences.Default.Set(keyName, key.ToString());
            }

            var result = await Api.PurchaseShopItemAsync(new PurchaseShopItemRequest(item.Id, 1, key));
            if (result.IsSuccess && result.Value is not null)
            {
                Preferences.Default.Remove(keyName);
                Service<ISoundEffectService>().Play(SoundEffect.Purchase);
                await Service<ILocalWalletRepository>().SaveSnapshotAsync(result.Value.Wallet);
                bool isOutfit = item.Category is ShopItemCategory.AvatarPart or ShopItemCategory.Frame;
                if (!isOutfit || !await Service<ICeremonyLauncher>().ShowOutfitAsync(item.Code, item.Name))
                {
                    await Service<IRewardQueue>().EnqueueAsync(RewardEvent.ItemReceived(
                        itemCode: item.Code, itemName: item.Name, quantity: result.Value.QuantityPurchased, iconKey: item.IconKey));
                }

                await ReloadAsync();
                return;
            }

            bool unknown = result.ErrorCode == "NETWORK_ERROR" || result.ErrorCode?.StartsWith("HTTP_5", StringComparison.Ordinal) == true;
            if (!unknown) Preferences.Default.Remove(keyName);
            await Dialogs.AlertAsync(AppStrings.ChuaMuaDuoc, unknown
                ? AppStrings.MangChapChonBamMuaLai
                : result.UserMessage(AppStrings.GiaoDichKhongThucHienDuoc));
        }
        finally
        {
            _buying = false;
        }
    }
}
