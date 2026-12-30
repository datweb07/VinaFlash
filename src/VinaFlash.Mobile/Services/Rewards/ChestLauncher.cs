using VinaFlash.Mobile.Components;
using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Events;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>Nơi duy nhất mở rương thật: gọi máy chủ, lưu ví, rồi mới bật nắp. Trả về true nếu đã nhận.</summary>
public interface IChestLauncher
{
    Task<bool> OpenQuestAsync(Guid questId);
    Task<bool> OpenFriendQuestAsync(Guid questId);
    Task<bool> OpenUnitAsync(Guid unitId);

    /// <summary>Quà bạn tặng: hộp rơi xuống, tự tháo nơ rồi hiện người gửi.</summary>
    Task<bool> OpenGiftAsync(GiftInboxItemDto gift);

    /// <summary>Mốc sự kiện (rương) hoặc quà hôm nay (hộp quà). Trả về điều máy chủ đã xác nhận, hoặc null.</summary>
    Task<ClaimEventRewardResponseDto?> OpenEventAsync(bool isGift, string title, string currencyName, string currencyIcon, Func<Task<Result<ClaimEventRewardResponseDto>>> claim);
}

public sealed class ChestLauncher(
    IApiClient api,
    ISyncService sync,
    ILocalWalletRepository wallets,
    IVfOverlayService overlays,
    ISoundEffectService sound,
    IHapticFeedbackService haptic) : IChestLauncher
{
    private readonly SemaphoreSlim _one = new(1, 1);

    public Task<bool> OpenQuestAsync(Guid questId) => OpenAsync("quest", async () =>
    {
        var result = await api.ClaimQuestRewardAsync(questId);
        if (result.Value is not { } claim) return Failed(result.UserMessage(AppStrings.BanThuLaiSauNhe));
        await wallets.SaveSnapshotAsync(claim.Wallet);
        return claim.IsAlreadyClaimed
            ? Opened()
            : Got(claim.CoinsAwarded, claim.GemsAwarded, claim.ItemCodeAwarded is null ? null : AppStrings.MotVatPham);
    });

    public Task<bool> OpenFriendQuestAsync(Guid questId) => OpenAsync("quest", async () =>
    {
        var result = await api.ClaimFriendsQuestAsync(questId);
        if (result.Value is not { } claim) return Failed(result.UserMessage(AppStrings.BanThuLaiSauNhe));
        await wallets.SaveSnapshotAsync(claim.Wallet);
        return claim.IsAlreadyClaimed ? Opened() : Got(claim.CoinsAwarded, claim.GemsAwarded);
    });

    public Task<bool> OpenUnitAsync(Guid unitId) => OpenAsync("", async () =>
    {
        // Máy chủ phải có đủ bài đã học rồi mới cho mở
        await sync.SyncNowAsync();
        var result = await api.OpenUnitChestAsync(unitId);
        if (result.Value is not { } chest)
        {
            // Nói đúng lý do: không phải lỗi nào cũng do mạng
            return Failed(result.ErrorCode switch
            {
                "NETWORK_ERROR" => AppStrings.KiemTraKetNoiMangRoi,
                "SESSION_EXPIRED" => AppStrings.PhienDaHetHanBanDang,
                "HTTP_409" => AppStrings.CoBaiTrongChuongChuaDuoc,
                "HTTP_404" => AppStrings.TinhNangRuongChuaSanSang,
                _ => AppStrings.DaCoLoiPhiaHeThong
            });
        }

        var wallet = await api.GetWalletAsync();
        if (wallet.Value is { } latest) await wallets.SaveSnapshotAsync(latest);
        return chest.AlreadyOpened ? Opened() : Got(chest.Coins, chest.Gems);
    });

    public Task<bool> OpenGiftAsync(GiftInboxItemDto gift) =>
        OpenAsync(new ChestSkin(Title: gift.GiftName, Sender: gift.SenderDisplayName, SenderAvatar: gift.SenderAvatar ?? AvatarDefaults.For(gift.SenderUserId), IsGift: true, AutoOpen: true), async () =>
        {
            var result = await api.OpenGiftAsync(gift.GiftId);
            if (result.Value is not { } opened) return Failed(result.UserMessage(AppStrings.KiemTraKetNoiRoiThu));
            await wallets.SaveSnapshotAsync(opened.Wallet);
            if (opened.IsAlreadyOpened) return new(null, AppStrings.QuaDaMoTruocDo, CanRetry: false);
            return opened.RewardKind == GiftRewardKind.Coins
                ? Got(opened.RewardAmount, 0)
                : new(new ChestLoot(0, 0, opened.GiftName, opened.RewardKind == GiftRewardKind.StreakFreeze ? VfIcons.StreakFreeze : VfIcons.Xp));
        });

    public async Task<ClaimEventRewardResponseDto?> OpenEventAsync(bool isGift, string title, string currencyName, string currencyIcon, Func<Task<Result<ClaimEventRewardResponseDto>>> claim)
    {
        ClaimEventRewardResponseDto? confirmed = null;
        await OpenAsync(new ChestSkin(isGift ? "" : "event", title, IsGift: isGift, AutoOpen: isGift), async () =>
        {
            var result = await claim();
            if (result.Value is not { } reward) return Failed(result.UserMessage(AppStrings.BanThuLaiSau));
            await wallets.SaveSnapshotAsync(reward.Wallet);
            confirmed = reward;
            if (reward.IsAlreadyClaimed) return isGift ? new(null, AppStrings.QuaDaMoTruocDo, CanRetry: false) : Opened();
            string? item = reward.EventCurrencyAwarded > 0 ? $"+{reward.EventCurrencyAwarded} {currencyName}"
                : reward.ItemCodeAwarded is not null ? reward.Title : null;
            return new(new ChestLoot(reward.CoinsAwarded, reward.GemsAwarded, item,
                reward.EventCurrencyAwarded > 0 ? currencyIcon : ItemImage(reward.ItemCodeAwarded)));
        });
        return confirmed;
    }

    private static string? ItemImage(string? code) => code switch
    {
        null => null,
        _ when code.Contains("freeze", StringComparison.OrdinalIgnoreCase) => VfIcons.StreakFreeze,
        _ when code.StartsWith("title", StringComparison.OrdinalIgnoreCase) => VfIcons.ProfileTitle,
        _ when code.StartsWith("frame_", StringComparison.Ordinal) => VfIcons.AvatarFrame,
        _ when code.StartsWith("hat_", StringComparison.Ordinal) => VfIcons.Outfit,
        _ => BigArt.UnknownItem
    };

    private Task<bool> OpenAsync(string palette, Func<Task<ChestClaim<ChestLoot>>> claim) => OpenAsync(new ChestSkin(palette), claim);

    private async Task<bool> OpenAsync(ChestSkin skin, Func<Task<ChestClaim<ChestLoot>>> claim)
    {
        // Chạm dồn dập: chỉ mở một rương mỗi lúc
        if (!await _one.WaitAsync(0)) return false;
        try
        {
            WalletDto? before = null;
            try
            {
                before = await wallets.GetCachedWalletAsync();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine(ex.Message);
            }

            bool alreadyOpened = false;
            var loot = await overlays.CelebrateAsync(() => new ChestOpeningPage(skin, async () =>
            {
                var result = await claim();
                alreadyOpened |= !result.CanRetry;
                return result;
            }, sound, haptic, before is null ? null : new ChestWallet(before.Coins, before.Gems)));
            return loot is not null || alreadyOpened;
        }
        finally
        {
            _one.Release();
        }
    }

    private static ChestClaim<ChestLoot> Got(int coins, int gems, string? item = null) => new(new ChestLoot(coins, gems, item));
    private static ChestClaim<ChestLoot> Failed(string message) => new(null, message);

    /// <summary>Đã nhận ở máy khác: không diễn như vừa được thưởng.</summary>
    private static ChestClaim<ChestLoot> Opened() => new(null, AppStrings.RuongDaMoTruocDo, CanRetry: false);
}
