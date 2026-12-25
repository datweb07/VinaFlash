using VinaFlash.Mobile.Components;
using System.Text.Json;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Resources.Strings;

namespace VinaFlash.Mobile.Services.Rewards;

/// <summary>Nơi duy nhất dựng màn ăn mừng: chọn vật thể, tiếng và mức độ cho từng loại phần thưởng.</summary>
public interface ICeremonyLauncher
{
    Task ShowAsync(RewardEvent reward);

    /// <summary>Trang phục mới, kèm nút "Mặc ngay". Trả về false nếu món này không phải trang phục đã mở.</summary>
    Task<bool> ShowOutfitAsync(string itemCode, string itemName);

    /// <summary>Kết quả tuần của giải đấu; nút chính nhận thưởng thật. Trả về true nếu đã nhận.</summary>
    Task<bool> ShowLeagueAsync(PendingLeagueRewardDto reward, Func<Task<string?>> claim);
}

public sealed class CeremonyLauncher(
    IApiClient api,
    IVfOverlayService overlays,
    ISoundEffectService sound,
    IHapticFeedbackService haptic) : ICeremonyLauncher
{
    public Task ShowAsync(RewardEvent reward) => ShowAsync(() => ScriptFor(reward));

    public async Task<bool> ShowOutfitAsync(string itemCode, string itemName)
    {
        var wardrobe = (await api.GetAvatarWardrobeAsync()).Value;
        if (wardrobe is null || AvatarOutfit.PartOf(wardrobe, itemCode) is not { } part) return false;

        var dressed = AvatarOutfit.Wear(wardrobe.Equipped, part);
        bool worn = await ShowAsync(() => new CeremonyScript(new OutfitStage(wardrobe.Equipped, dressed, part), AppStrings.TrangPhucMoi, itemName)
        {
            Sound = SoundEffect.Badge,
            ActionText = AppStrings.MacNgay,
            DismissText = AppStrings.Later,
            Action = async () =>
            {
                var saved = await api.UpdateMyAvatarAsync(AvatarOutfit.ToRequest(dressed));
                return saved.IsSuccess ? null : AppStrings.ChuaMacDuocThuLai;
            }
        });
        if (worn) overlays.Toast(AppStrings.DaMacDoMoi);
        return true;
    }

    public Task<bool> ShowLeagueAsync(PendingLeagueRewardDto reward, Func<Task<string?>> claim)
    {
        var plan = LeagueCeremonyPlan.For(reward.Tier, reward.NextTier, reward.Outcome);
        string detail = string.Format(AppStrings.VeDichHangXuKimCuongFormat, reward.FinalRank, reward.RewardCoins, reward.RewardGems);
        var (title, subtitle) = reward.Outcome switch
        {
            LeagueOutcome.Promoted => (AppStrings.BanDaThangHang, detail),
            LeagueOutcome.Demoted => (AppStrings.TuanNayBanXuongHang, $"{AppStrings.XuongHangKhichLe}\n{detail}"),
            _ => (AppStrings.BanDaGiuHang, $"{AppStrings.GiuHangKhichLe}\n{detail}")
        };
        return ShowAsync(() => new CeremonyScript(new CupStage(plan), title, subtitle)
        {
            Grand = plan.Celebrates,
            Sparks = plan.Celebrates,
            Sound = plan.Celebrates ? SoundEffect.LeagueUp : SoundEffect.WordSnap,
            Climb = plan.Celebrates && reward.FinalRank > 0 ? new RankClimbView(reward.FinalRank, AppStrings.Ban, IPlatformApplication.Current?.Services.GetService<MyAvatar>()?.Current) : null,
            ActionText = AppStrings.NhanThuong,
            Action = claim
        });
    }

    private Task<bool> ShowAsync(Func<CeremonyScript> script) =>
        overlays.CelebrateAsync(() => new RewardCeremonyPage(script(), sound, haptic));

    private static CeremonyScript ScriptFor(RewardEvent reward)
    {
        var plan = CeremonyPlan.For(reward);
        CeremonyStage stage = plan.Kind switch
        {
            CeremonyKind.Medal => new MedalStage(plan.Medal),
            CeremonyKind.Flame => new FlameStage(),
            CeremonyKind.Cup => new CupStage(new LeagueCeremonyPlan(LeagueTier.Bronze, LeagueTier.Bronze, false)),
            CeremonyKind.Outfit => new OutfitStage(null, ReadAvatar(reward), null),
            _ => new LootStage(ImageOf(reward))
        };
        return new CeremonyScript(stage, reward.Title, reward.Subtitle)
        {
            Grand = plan.Grand,
            Sound = plan.Sound,
            IsProvisional = reward.IsProvisional,
            Counter = CounterOf(reward)
        };
    }

    private static string ImageOf(RewardEvent reward) => reward.Type switch
    {
        RewardEventType.CoinsReceived => VfIcons.Coin,
        RewardEventType.GemsReceived => VfIcons.Gem,
        RewardEventType.GiftReceived => VfIcons.Gift,
        RewardEventType.XpGained or RewardEventType.DailyGoalReached or RewardEventType.LessonCompleted => VfIcons.Xp,
        // Trang sự kiện gửi thẳng tên ảnh của vật phẩm mùa này
        RewardEventType.EventReward => reward.IconKey is { } key && key.EndsWith(".png", StringComparison.Ordinal) ? key : VfIcons.EventToken,
        _ => reward.IconKey switch
        {
            "streak_freeze" => VfIcons.StreakFreeze,
            "xp_boost" => VfIcons.Xp,
            "frame_gold" => VfIcons.AvatarFrame,
            "avatar_hat" => VfIcons.Outfit,
            _ => VfIcons.Chest
        }
    };

    /// <summary>Chỉ thêm dòng số khi tiêu đề chưa nói con số đó.</summary>
    private static (int, Func<int, string>)? CounterOf(RewardEvent reward) =>
        reward is { Type: RewardEventType.LessonCompleted, Amount: > 0 } ? (reward.Amount, v => $"+{v} XP") : null;

    private static AvatarConfigDto? ReadAvatar(RewardEvent reward)
    {
        try
        {
            return reward.MetadataJson is { Length: > 0 } json ? JsonSerializer.Deserialize<AvatarConfigDto>(json) : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
