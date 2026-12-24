using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed Huân chương nhiều bậc (Đồng/Bạc/Vàng/Kim cương) và Nhiệm vụ Hằng ngày / Hằng tuần / Hằng tháng (idempotent).
/// </summary>
public static class QuestAndMedalSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        var medals = new Achievement[]
        {
            new()
            {
                Code = "MEDAL_XP_CHAMPION",
                Title = "Huân chương Nhà Vô Địch XP",
                Description = "Tích lũy điểm kinh nghiệm qua từng mốc Đồng / Bạc / Vàng / Kim cương.",
                IconName = "medal_xp",
                Kind = AchievementKind.Medal,
                Rarity = RewardRarity.Rare,
                RuleType = AchievementRuleType.TotalXp,
                Threshold = 100,
                BronzeThreshold = 100,
                SilverThreshold = 500,
                GoldThreshold = 1500,
                DiamondThreshold = 4000,
                RewardCoins = 30,
                RewardGems = 10,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "MEDAL_PRACTICE_MASTER",
                Title = "Huân chương Chăm Luyện",
                Description = "Hoàn thành các phiên tự luyện tập tại Trung tâm luyện tập.",
                IconName = "medal_practice",
                Kind = AchievementKind.Medal,
                Rarity = RewardRarity.Rare,
                RuleType = AchievementRuleType.PracticeSessionsCompleted,
                Threshold = 1,
                BronzeThreshold = 1,
                SilverThreshold = 5,
                GoldThreshold = 15,
                DiamondThreshold = 30,
                RewardCoins = 25,
                RewardGems = 8,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "MEDAL_PERFECT_STREAK",
                Title = "Huân chương Chuỗi Hoàn Hảo",
                Description = "Đạt 100% chính xác liên tiếp qua nhiều bài học.",
                IconName = "medal_perfect",
                Kind = AchievementKind.Medal,
                Rarity = RewardRarity.Epic,
                RuleType = AchievementRuleType.ConsecutivePerfectLessons,
                Threshold = 1,
                BronzeThreshold = 1,
                SilverThreshold = 3,
                GoldThreshold = 7,
                DiamondThreshold = 15,
                RewardCoins = 40,
                RewardGems = 15,
                IsActive = true,
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        var existingAchCodes = (await db.Achievements
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(a => a.Code)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var m in medals)
        {
            if (!existingAchCodes.Contains(m.Code))
            {
                db.Achievements.Add(m);
            }
        }

        var quests = new QuestDefinition[]
        {
            new()
            {
                Code = "DAILY_SPEAK_2",
                Title = "Đọc to đúng 2 câu",
                Description = "Dùng micro trả lời đúng 2 câu luyện nói trong bài học.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.SpeakingExercisesCompleted,
                TargetValue = 2,
                RewardCoins = 20,
                SortOrder = 21,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_SPEAK_4",
                Title = "Đọc to đúng 4 câu",
                Description = "Dùng micro trả lời đúng 4 câu luyện nói trong bài học.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.SpeakingExercisesCompleted,
                TargetValue = 4,
                RewardCoins = 30,
                SortOrder = 22,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_XP_30",
                Title = "Kiếm 30 XP hôm nay",
                Description = "Học bài hoặc luyện tập để đạt 30 XP.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.TotalXp,
                TargetValue = 30,
                RewardCoins = 20,
                SortOrder = 11,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_XP_50",
                Title = "Kiếm 50 XP hôm nay",
                Description = "Một ngày bứt tốc: đạt 50 XP.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.TotalXp,
                TargetValue = 50,
                RewardCoins = 30,
                SortOrder = 12,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_LESSON_2",
                Title = "Hoàn thành 2 bài học",
                Description = "Vượt qua 2 bài trên lộ trình.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.LessonsCompleted,
                TargetValue = 2,
                RewardCoins = 25,
                SortOrder = 13,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_LESSON_3",
                Title = "Hoàn thành 3 bài học",
                Description = "Vượt qua 3 bài trên lộ trình.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.LessonsCompleted,
                TargetValue = 3,
                RewardCoins = 35,
                SortOrder = 14,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_PRACTICE_1",
                Title = "Làm 1 phiên luyện tập",
                Description = "Vào tab Luyện tập và làm xong một phiên.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.PracticeSessionsCompleted,
                TargetValue = 1,
                RewardCoins = 15,
                SortOrder = 15,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_PRACTICE_2",
                Title = "Làm 2 phiên luyện tập",
                Description = "Hai phiên luyện tập trong ngày.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.PracticeSessionsCompleted,
                TargetValue = 2,
                RewardCoins = 25,
                SortOrder = 16,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_CARDS_10",
                Title = "Ôn 10 thẻ từ vựng",
                Description = "Ôn thẻ đến hạn trong bộ thẻ của bạn.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.CardsReviewed,
                TargetValue = 10,
                RewardCoins = 15,
                SortOrder = 17,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_CARDS_20",
                Title = "Ôn 20 thẻ từ vựng",
                Description = "Ôn kỹ 20 thẻ để nhớ lâu hơn.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.CardsReviewed,
                TargetValue = 20,
                RewardCoins = 25,
                SortOrder = 18,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_PERFECT_1",
                Title = "Học 1 bài không sai câu nào",
                Description = "Trả lời đúng hết mọi câu trong một bài.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.PerfectLessons,
                TargetValue = 1,
                RewardCoins = 20,
                SortOrder = 19,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_PERFECT_2",
                Title = "Học 2 bài không sai câu nào",
                Description = "Hai bài đúng tuyệt đối trong ngày.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.PerfectLessons,
                TargetValue = 2,
                RewardCoins = 35,
                SortOrder = 20,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_XP_20",
                Title = "Kiếm 20 XP hôm nay",
                Description = "Học bài hoặc tự luyện tập để đạt tối thiểu 20 XP trong ngày.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.TotalXp,
                TargetValue = 20,
                RewardCoins = 15,
                RewardGems = 0,
                SortOrder = 1,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "DAILY_LESSON_1",
                Title = "Hoàn thành 1 bài học",
                Description = "Vượt qua ít nhất 1 bài học lộ trình trong hôm nay.",
                Period = QuestPeriod.Daily,
                RuleType = AchievementRuleType.LessonsCompleted,
                TargetValue = 1,
                RewardCoins = 15,
                RewardGems = 0,
                SortOrder = 2,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "WEEKLY_LESSONS_5",
                Title = "Chinh phục 5 bài học tuần này",
                Description = "Hoàn thành 5 lượt bài học trong tuần hiện tại.",
                Period = QuestPeriod.Weekly,
                RuleType = AchievementRuleType.LessonsCompleted,
                TargetValue = 5,
                RewardCoins = 40,
                RewardGems = 5,
                SortOrder = 3,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "WEEKLY_PRACTICE_3",
                Title = "3 phiên tự luyện tập tuần này",
                Description = "Rèn kỹ năng yếu với 3 phiên tại Trung tâm tự luyện tập.",
                Period = QuestPeriod.Weekly,
                RuleType = AchievementRuleType.PracticeSessionsCompleted,
                TargetValue = 3,
                RewardCoins = 35,
                RewardGems = 5,
                SortOrder = 4,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "MONTHLY_XP_300",
                Title = "Tích lũy 300 XP trong tháng",
                Description = "Duy trì thói quen học đều đặn để đạt 300 XP trong tháng.",
                Period = QuestPeriod.Monthly,
                RuleType = AchievementRuleType.TotalXp,
                TargetValue = 300,
                RewardCoins = 100,
                RewardGems = 15,
                SortOrder = 5,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "MONTHLY_CARDS_50",
                Title = "Ôn tập 50 thẻ từ vựng trong tháng",
                Description = "Ôn flashcard SM-2 ít nhất 50 lượt trong tháng này.",
                Period = QuestPeriod.Monthly,
                RuleType = AchievementRuleType.CardsReviewed,
                TargetValue = 50,
                RewardCoins = 80,
                RewardGems = 10,
                SortOrder = 6,
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        var existingQuestCodes = (await db.QuestDefinitions
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(q => q.Code)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var q in quests)
        {
            if (!existingQuestCodes.Contains(q.Code))
            {
                db.QuestDefinitions.Add(q);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
