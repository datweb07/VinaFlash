#if DEBUG || VF_LAB
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Events;
using VinaFlash.Application.League;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Enums;
using VinaFlash.Mobile.Components;
using VinaFlash.Mobile.Components.Rewards;
using VinaFlash.Mobile.Services;
using VinaFlash.Mobile.Services.Rewards;

namespace VinaFlash.Mobile.Views.DevTools;

/// <summary>Mọi màn ăn mừng với dữ liệu giả, dùng cho phòng thử và kịch bản chụp ảnh.</summary>
internal static class LabCeremonies
{
    public static readonly (string Text, string Kind)[] All =
    [
        ("Lên hạng", "cup:up"), ("Giữ hạng", "cup:stay"), ("Xuống hạng", "cup:down"),
        ("Huy hiệu đồng", "medal:Bronze"), ("Bạc", "medal:Silver"), ("Vàng", "medal:Gold"), ("Kim cương", "medal:Diamond"),
        ("Mũ Noel", "outfit:hat_santa"), ("Khăn đóng", "outfit:hat_khan_dong"), ("Nón lá", "outfit:hat_conical_vn"), ("Khung sen", "outfit:frame_golden_lotus"),
        ("Mốc chuỗi", "flame:"), ("Xu", "loot:coin.png"), ("Kim cương", "loot:gem.png"), ("Điểm", "loot:xp.png"), ("Khiên", "loot:shield.png"),
        ("Vật phẩm sự kiện", "loot:ev_snowflake.png"), ("Tạm tính", "loot:xp.png?")
    ];

    public static CeremonyScript Script(string kind, Func<Task<string?>>? server = null)
    {
        var (name, arg) = (kind.Split(':')[0], kind.Split(':')[1]);
        server ??= () => Task.FromResult<string?>(null);
        switch (name)
        {
            case "cup":
                var plan = arg switch
                {
                    "up" => LeagueCeremonyPlan.For(LeagueTier.Silver, LeagueTier.Gold, LeagueOutcome.Promoted),
                    "down" => LeagueCeremonyPlan.For(LeagueTier.Gold, LeagueTier.Silver, LeagueOutcome.Demoted),
                    _ => LeagueCeremonyPlan.For(LeagueTier.Platinum, LeagueTier.Platinum, LeagueOutcome.Stayed)
                };
                string title = arg switch { "up" => "Bạn đã thăng hạng!", "down" => "Tuần này bạn xuống hạng", _ => "Bạn đã giữ hạng" };
                string note = arg switch { "up" => "", "down" => "Không sao cả, tuần này mình lấy lại nhé\n", _ => "Tuần mới rồi, mình cùng vươn lên nhé\n" };
                return new CeremonyScript(new CupStage(plan), title, note + "Về đích hạng 2 · +50 xu · +3 kim cương")
                {
                    Grand = plan.Celebrates, Sparks = plan.Celebrates, Sound = plan.Celebrates ? SoundEffect.LeagueUp : SoundEffect.WordSnap,
                    Climb = plan.Celebrates ? new RankClimbView(2, "Bạn", null) : null, ActionText = "NHẬN THƯỞNG", Action = server
                };
            case "medal":
                var medal = CeremonyPlan.Badge(Enum.Parse<MedalTier>(arg));
                return new CeremonyScript(new MedalStage(medal.Medal), "Người bền bỉ", "Học 30 ngày trong một tháng") { Grand = medal.Grand, Sound = medal.Sound };
            case "outfit":
                var avatar = new AvatarConfigDto("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", "hat_none", "acc_none", "frame_none");
                return new CeremonyScript(new OutfitStage(avatar, AvatarOutfit.Wear(avatar, arg), arg), "Trang phục mới", "Mũ mùa lễ hội")
                {
                    Sound = SoundEffect.Badge, ActionText = "MẶC NGAY", DismissText = "Để sau", Action = server
                };
            case "flame":
                return new CeremonyScript(new FlameStage(), "Chuỗi 30 ngày!", "Phong độ tuyệt vời") { Grand = true, Sound = SoundEffect.StreakMilestone };
            default:
                bool provisional = arg.EndsWith('?');
                return new CeremonyScript(new LootStage(arg.TrimEnd('?')), "+20", "Đã cộng vào ví của bạn") { Sound = SoundEffect.Coin, IsProvisional = provisional };
        }
    }

    public static async Task<RewardCeremonyPage> ShowAsync(string kind, Func<Task<string?>>? server = null)
    {
        var services = IPlatformApplication.Current!.Services;
        var page = new RewardCeremonyPage(Script(kind, server), services.GetRequiredService<ISoundEffectService>(), services.GetRequiredService<IHapticFeedbackService>());
        await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
        return page;
    }

    /// <summary>Rương theo màu; <paramref name="broken"/> thì lần gọi đầu báo mất mạng.</summary>
    public static async Task ChestAsync(string palette, int serverDelay, bool broken)
    {
        var services = IPlatformApplication.Current!.Services;
        int calls = 0;
        await AppShell.Main.Navigation.PushModalAsync(new ChestOpeningPage(new ChestSkin(palette), async () =>
        {
            await Task.Delay(serverDelay);
            return broken && calls++ == 0 ? new ChestClaim<ChestLoot>(null, "Mạng đang chập chờn") : new ChestClaim<ChestLoot>(new ChestLoot(50, 5));
        }, services.GetRequiredService<ISoundEffectService>(), services.GetRequiredService<IHapticFeedbackService>(), new ChestWallet(1240, 36)), animated: false);
    }

    /// <summary>Đơn nạp vừa nhận đủ tiền.</summary>
    public static PaymentOrderDto PaidOrder() => new(Guid.NewGuid(), "VF000000", "Túi kim cương", 49000, 300, PaymentOrderStatus.Paid, 49000, DateTime.UtcNow.AddMinutes(-2), DateTime.UtcNow.AddMinutes(20), DateTime.UtcNow, 0, null);

    public static async Task<ChestOpeningPage> GiftAsync(int serverDelay = 300, bool wallet = true)
    {
        var services = IPlatformApplication.Current!.Services;
        var page = new ChestOpeningPage(new ChestSkin(Title: "Túi xu nhỏ", Sender: "Lan Anh", IsGift: true, AutoOpen: true), async () =>
        {
            await Task.Delay(serverDelay);
            return new ChestClaim<ChestLoot>(new ChestLoot(20, 0));
        }, services.GetRequiredService<ISoundEffectService>(), services.GetRequiredService<IHapticFeedbackService>(), wallet ? new ChestWallet(120, 8) : null);
        await AppShell.Main.Navigation.PushModalAsync(page, animated: false);
        return page;
    }

    // ---------------------------------------------------------------- Trang cần máy chủ, vẽ bằng dữ liệu giả

    public static LeagueOverviewDto League()
    {
        string[] names = ["Minh", "Lan Anh", "Bạn", "Hà", "Tuấn", "Vy", "Khoa", "Ngọc"];
        return new LeagueOverviewDto(Guid.NewGuid(), "2026-W52", LeagueTier.Silver, "Hạng Bạc", 3, DateTime.UtcNow.AddDays(2), 3, 7, 3, 180, false,
            new PendingLeagueRewardDto(Guid.NewGuid(), "2026-W51", LeagueTier.Bronze, LeagueTier.Silver, 2, LeagueOutcome.Promoted, 50, 3),
            [.. names.Select((n, i) => new LeagueStandingEntryDto(i + 1, Guid.NewGuid(), n, n.ToLowerInvariant(), 260 - i * 30, i == 2, i < 3 ? "Promotion" : i > 5 ? "Demotion" : "Safe", false))]);
    }


    public static EventsData Festival(int lit, bool tet)
    {
        int[] marks = [5, 15, 30, 50, 80];
        int earned = lit == 0 ? 0 : marks[lit - 1];
        var theme = SeasonalThemeConfigDto.OfflineFallback with { MascotHatKey = tet ? "khan_dong" : "santa" };
        var summary = new SeasonalEventSummaryDto(Guid.Parse(tet ? "11111111-0000-0000-0000-000000000001" : "11111111-0000-0000-0000-000000000002"), "lab",
            tet ? "Tết sum vầy" : "Giáng sinh", "", DateTime.UtcNow.AddDays(-3), DateTime.UtcNow.AddDays(6), "Asia/Ho_Chi_Minh", 1, SeasonalEventStatus.Active, false,
            tet ? "banh_chung" : "snowflake", tet ? "bánh chưng" : "bông tuyết", "", earned, earned, theme);
        return new EventsData([new SeasonalEventDetailDto(summary, [],
            [.. marks.Select((m, i) => new EventRewardTierDto(Guid.NewGuid(), i + 1, m, $"Mốc {i + 1}", i == 4 ? EventRewardKind.AvatarPart : EventRewardKind.Coins, 20, i == 4 ? "hat_santa" : null, i < lit, i < lit - 1))],
            [], [new EventDailyGiftDto(1, 1, 3, true, false), new EventDailyGiftDto(2, 2, 5, false, true), new EventDailyGiftDto(3, 3, 8, false, false)], 2, DateTime.UtcNow.AddHours(5))]);
    }
}
#endif
