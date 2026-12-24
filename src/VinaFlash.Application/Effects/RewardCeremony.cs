using VinaFlash.Application.Rewards;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Effects;

/// <summary>Cảnh diễn của một phần thưởng: mỗi loại có vật thể và chuyển động riêng.</summary>
public enum CeremonyKind { Loot, Medal, Outfit, Flame, Cup }

/// <summary>Cách ăn mừng một phần thưởng (mục 6.0): càng hiếm càng lớn, chuyện thường ngày thì gọn.</summary>
/// <param name="Grand">Cấp 4: tia sáng xoay và pháo giấy. Ngược lại chỉ có tia lửa nhỏ.</param>
public sealed record CeremonyPlan(CeremonyKind Kind, bool Grand, SoundEffect Sound, MedalTier Medal = MedalTier.None)
{
    public static CeremonyPlan For(RewardEvent reward) => reward.Type switch
    {
        RewardEventType.BadgeUnlocked => Badge(MedalTierOf(reward)),
        RewardEventType.MedalUnlocked => Badge(MedalTierOf(reward)),
        RewardEventType.AvatarUnlocked => new(CeremonyKind.Outfit, false, SoundEffect.Badge),
        RewardEventType.StreakMilestone => new(CeremonyKind.Flame, true, SoundEffect.StreakMilestone),
        RewardEventType.LeagueChanged => new(CeremonyKind.Cup, true, SoundEffect.LeagueUp),
        RewardEventType.DailyGoalReached or RewardEventType.LessonCompleted => new(CeremonyKind.Loot, false, SoundEffect.LessonDone),
        RewardEventType.CoinsReceived => new(CeremonyKind.Loot, false, SoundEffect.Coin),
        RewardEventType.GemsReceived => new(CeremonyKind.Loot, false, SoundEffect.Gem),
        RewardEventType.EventReward => new(CeremonyKind.Loot, false, SoundEffect.EventLight),
        RewardEventType.GiftReceived => new(CeremonyKind.Loot, false, SoundEffect.ChestOpen),
        _ => new(CeremonyKind.Loot, false, SoundEffect.Combo5)
    };

    /// <summary>Chỉ huy hiệu vàng và kim cương mới được ăn mừng cấp 4.</summary>
    public static CeremonyPlan Badge(MedalTier tier) => new(CeremonyKind.Medal, tier >= MedalTier.Gold, SoundEffect.Badge, tier);

    /// <summary>Hạng của huân chương nằm trong MetadataJson (cột có sẵn). Bản lưu cũ không ghi thì coi là đồng.</summary>
    public static MedalTier MedalTierOf(RewardEvent reward) =>
        Enum.TryParse<MedalTier>(reward.MetadataJson, out var tier) && Enum.IsDefined(tier) && tier != MedalTier.None ? tier : MedalTier.Bronze;
}

/// <summary>Cảnh kết quả tuần của giải đấu. Chỉ lên hạng mới vỡ cúp cũ, có pháo giấy và tiếng lớn.</summary>
public sealed record LeagueCeremonyPlan(LeagueTier From, LeagueTier To, bool Celebrates)
{
    public static LeagueCeremonyPlan For(LeagueTier from, LeagueTier next, LeagueOutcome outcome) =>
        outcome == LeagueOutcome.Promoted && next > from
            ? new(from, next, true)
            // Trụ hạng hoặc xuống hạng: hiện thẳng cúp của tuần tới, không diễn cảnh mất cúp
            : new(next, next, false);
}
