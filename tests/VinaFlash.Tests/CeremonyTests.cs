using VinaFlash.Application.Avatar;
using VinaFlash.Application.Effects;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Services;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Tests;

public sealed class CeremonyTests
{
    [Theory]
    [InlineData(MedalTier.Bronze, false)]
    [InlineData(MedalTier.Silver, false)]
    [InlineData(MedalTier.Gold, true)]
    [InlineData(MedalTier.Diamond, true)]
    public void Medal_OnlyRareTiers_GetTheGrandCeremony(MedalTier tier, bool grand)
    {
        var plan = CeremonyPlan.For(RewardEvent.MedalUnlocked("Bền bỉ", "Đã nhận", tier));
        Assert.Equal(new CeremonyPlan(CeremonyKind.Medal, grand, SoundEffect.Badge, tier), plan);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("99")]
    [InlineData("None")]
    [InlineData("{\"x\":1}")]
    public void Medal_FromOldSavedData_FallsBackToBronze(string? metadata) =>
        Assert.Equal(MedalTier.Bronze, CeremonyPlan.MedalTierOf(new RewardEvent { Type = RewardEventType.MedalUnlocked, MetadataJson = metadata }));

    [Fact]
    public void EveryRewardType_HasAPlan_AndDailyThingsStaySmall()
    {
        foreach (var type in Enum.GetValues<RewardEventType>()) Assert.NotNull(CeremonyPlan.For(new RewardEvent { Type = type }));
        foreach (var type in new[] { RewardEventType.XpGained, RewardEventType.CoinsReceived, RewardEventType.GemsReceived, RewardEventType.ItemReceived })
        {
            Assert.False(CeremonyPlan.For(new RewardEvent { Type = type }).Grand);
        }
    }

    [Fact]
    public void League_OnlyPromotion_BreaksTheOldCup()
    {
        Assert.Equal(new(LeagueTier.Bronze, LeagueTier.Silver, true), LeagueCeremonyPlan.For(LeagueTier.Bronze, LeagueTier.Silver, LeagueOutcome.Promoted));
        Assert.Equal(new(LeagueTier.Gold, LeagueTier.Gold, false), LeagueCeremonyPlan.For(LeagueTier.Gold, LeagueTier.Gold, LeagueOutcome.Stayed));
        Assert.Equal(new(LeagueTier.Silver, LeagueTier.Silver, false), LeagueCeremonyPlan.For(LeagueTier.Gold, LeagueTier.Silver, LeagueOutcome.Demoted));
        // Đứng đầu hạng cao nhất: không có cúp nào mới hơn để ghép
        Assert.False(LeagueCeremonyPlan.For(LeagueTier.Diamond, LeagueTier.Diamond, LeagueOutcome.Promoted).Celebrates);
    }

    [Theory]
    [InlineData(0, 0, 5, 0, 0, false)]
    [InlineData(0, 2, 5, 0, 2, false)]
    [InlineData(2, 2, 5, 2, 2, false)]
    [InlineData(4, 5, 5, 4, 5, true)]
    [InlineData(5, 5, 5, 5, 5, false)]
    [InlineData(4, 1, 5, 1, 1, false)]
    [InlineData(0, 0, 0, 0, 0, false)]
    public void Festival_LightsOnlyNewLayers_Once(int seen, int lit, int total, int from, int to, bool completes) =>
        Assert.Equal(new FestivalLights(from, to, completes), FestivalLights.Plan(seen, lit, total));

    private static readonly Guid[] Ids = [.. Enumerable.Range(0, 4).Select(_ => Guid.NewGuid())];

    private static IReadOnlyList<RoadNode> Road(int unlocked) =>
        [.. Ids.Select((id, i) => new RoadNode(RoadNodeKind.Lesson, 1, "Chương 1", null, id, $"Bài {i}", i, 4, 10, i < unlocked - 1, i < unlocked, i == unlocked - 1, 0, null))];

    [Fact]
    public void Road_ShowsUnlock_OnlyForOneNewLesson()
    {
        Assert.Equal(2, RoadUnlock.Find(Road(2), Road(3)));
        Assert.Null(RoadUnlock.Find([], Road(1)));          // lần mở đầu tiên
        Assert.Null(RoadUnlock.Find(Road(2), Road(2)));     // không có gì mới
        Assert.Null(RoadUnlock.Find(Road(1), Road(4)));     // tải tiến độ từ máy khác
        Assert.Null(RoadUnlock.Find(Road(3), Road(2)));     // đổi tài khoản
    }

    [Fact]
    public void Outfit_ChangesOneLayer_AndOnlyWhatTheWardrobeOwns()
    {
        var avatar = new AvatarConfigDto("bg_sky", "body_hoodie_green", "face_happy", "hair_short_dark", null, null, null);
        Assert.Equal(avatar with { HatCode = "hat_santa" }, AvatarOutfit.Wear(avatar, "hat_santa"));
        Assert.Equal(avatar, AvatarOutfit.Wear(avatar, "shield_1"));

        AvatarPartDto Part(string code, string? shop, bool unlocked) => new(Guid.NewGuid(), code, code, AvatarLayerType.Hat, code, "", "", default, shop, unlocked, false);
        var wardrobe = new AvatarWardrobeDto(avatar, [Part("hat_conical_vn", "avatar_conical_hat", true), Part("hat_cap_blue", "avatar_cap", false)], [], [], []);
        Assert.Equal("hat_conical_vn", AvatarOutfit.PartOf(wardrobe, "avatar_conical_hat"));
        Assert.Equal("hat_conical_vn", AvatarOutfit.PartOf(wardrobe, "hat_conical_vn"));
        Assert.Null(AvatarOutfit.PartOf(wardrobe, "avatar_cap"));      // chưa mở
        Assert.Null(AvatarOutfit.PartOf(wardrobe, "streak_freeze"));   // không phải trang phục
    }
}
