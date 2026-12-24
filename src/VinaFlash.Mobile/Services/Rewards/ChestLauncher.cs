using VinaFlash.Application.Common;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>Nơi duy nhất mở rương thật: gọi máy chủ, lưu ví, rồi mới bật nắp. Trả về true nếu đã nhận.</summary>
public interface IChestLauncher
{
    Task<bool> OpenQuestAsync(Guid questId);
    Task<bool> OpenFriendQuestAsync(Guid questId);
    Task<bool> OpenUnitAsync(Guid unitId);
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

    private async Task<bool> OpenAsync(string palette, Func<Task<ChestClaim<ChestLoot>>> claim)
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
            var loot = await overlays.CelebrateAsync(() => new ChestOpeningPage(palette, async () =>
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
