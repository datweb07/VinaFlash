using System.Globalization;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Quests;

public sealed record UserAchievementMetrics(
    int LessonsCompleted,
    int TotalXp,
    int MaxStreakDays,
    int PerfectLessons,
    int CardsReviewed,
    int ConsecutivePerfectLessons,
    int SpeakingExercisesCompleted,
    int PracticeSessionsCompleted,
    int FriendsCount,
    int EventsParticipated);

public sealed record AchievementEvaluationChange(
    Achievement Achievement,
    MedalTier PreviousTier,
    MedalTier NewTier,
    bool IsFirstUnlock);

/// <summary>
/// Rule Engine 2.0 thuần Application (0 dependency DB/UI) đánh giá mở khóa Huy hiệu & nâng bậc Huân chương.
/// Đảm bảo idempotent tuyệt đối: cùng một trạng thái chỉ số chạy bao nhiêu lần cũng không bao giờ trao trùng.
/// </summary>
public static class AchievementRuleEngine
{
    public static int EvaluateMetric(AchievementRuleType ruleType, UserAchievementMetrics m) => ruleType switch
    {
        AchievementRuleType.LessonsCompleted => m.LessonsCompleted,
        AchievementRuleType.TotalXp => m.TotalXp,
        AchievementRuleType.StreakDays => m.MaxStreakDays,
        AchievementRuleType.PerfectLessons => m.PerfectLessons,
        AchievementRuleType.CardsReviewed => m.CardsReviewed,
        AchievementRuleType.ConsecutivePerfectLessons => m.ConsecutivePerfectLessons,
        AchievementRuleType.SpeakingExercisesCompleted => m.SpeakingExercisesCompleted,
        AchievementRuleType.PracticeSessionsCompleted => m.PracticeSessionsCompleted,
        AchievementRuleType.FriendsCount => m.FriendsCount,
        AchievementRuleType.EventsParticipated => m.EventsParticipated,
        _ => 0
    };

    public static MedalTier ResolveTier(Achievement achievement, int currentValue)
    {
        if (achievement.Kind == AchievementKind.Badge)
        {
            return currentValue >= achievement.Threshold ? MedalTier.Bronze : MedalTier.None;
        }

        int bronze = achievement.BronzeThreshold ?? achievement.Threshold;
        int silver = achievement.SilverThreshold ?? bronze * 3;
        int gold = achievement.GoldThreshold ?? bronze * 6;
        int diamond = achievement.DiamondThreshold ?? bronze * 12;

        if (currentValue >= diamond) return MedalTier.Diamond;
        if (currentValue >= gold) return MedalTier.Gold;
        if (currentValue >= silver) return MedalTier.Silver;
        if (currentValue >= bronze) return MedalTier.Bronze;
        return MedalTier.None;
    }

    public static int ResolveNextThreshold(Achievement achievement, MedalTier currentTier)
    {
        if (achievement.Kind == AchievementKind.Badge)
        {
            return achievement.Threshold;
        }

        int bronze = achievement.BronzeThreshold ?? achievement.Threshold;
        int silver = achievement.SilverThreshold ?? bronze * 3;
        int gold = achievement.GoldThreshold ?? bronze * 6;
        int diamond = achievement.DiamondThreshold ?? bronze * 12;

        return currentTier switch
        {
            MedalTier.None => bronze,
            MedalTier.Bronze => silver,
            MedalTier.Silver => gold,
            MedalTier.Gold => diamond,
            _ => diamond
        };
    }

    /// <summary>
    /// Đánh giá toàn bộ thành tích đang bật và trả về đúng các thành tích mới mở khóa hoặc vừa lên bậc cao hơn.
    /// </summary>
    public static IReadOnlyList<AchievementEvaluationChange> EvaluateChanges(
        IEnumerable<Achievement> activeDefinitions,
        IReadOnlyDictionary<Guid, UserAchievement> existingByAchievementId,
        UserAchievementMetrics metrics)
    {
        var changes = new List<AchievementEvaluationChange>();

        foreach (var def in activeDefinitions)
        {
            if (!def.IsActive) continue;

            int metricValue = EvaluateMetric(def.RuleType, metrics);
            var targetTier = ResolveTier(def, metricValue);
            if (targetTier == MedalTier.None) continue;

            if (!existingByAchievementId.TryGetValue(def.Id, out var existing))
            {
                changes.Add(new AchievementEvaluationChange(def, MedalTier.None, targetTier, IsFirstUnlock: true));
            }
            else if (targetTier > existing.AchievedTier)
            {
                changes.Add(new AchievementEvaluationChange(def, existing.AchievedTier, targetTier, IsFirstUnlock: false));
            }
        }

        return changes;
    }

    public static bool CanClaimAchievement(UserAchievement? userAchievement)
    {
        if (userAchievement is null || userAchievement.AchievedTier == MedalTier.None)
        {
            return false;
        }

        return userAchievement.AchievedTier > userAchievement.ClaimedTier && !userAchievement.IsRewardClaimed
            || userAchievement.AchievedTier > userAchievement.ClaimedTier;
    }

    /// <summary>
    /// Tạo khóa chu kỳ duy nhất cho Nhiệm vụ (Daily: yyyy-MM-dd, Weekly: yyyy-Www theo ISO 8601, Monthly: yyyy-MM).
    /// </summary>
    public static string ResolvePeriodKey(QuestPeriod period, DateOnly todayLocal) => period switch
    {
        QuestPeriod.Daily => todayLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
        QuestPeriod.Weekly => $"{ISOWeek.GetYear(todayLocal.ToDateTime(TimeOnly.MinValue))}-W{ISOWeek.GetWeekOfYear(todayLocal.ToDateTime(TimeOnly.MinValue)):D2}",
        QuestPeriod.Monthly => todayLocal.ToString("yyyy-MM", CultureInfo.InvariantCulture),
        _ => todayLocal.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
    };
}
