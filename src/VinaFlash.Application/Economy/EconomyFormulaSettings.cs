using System.Text.Json;

namespace VinaFlash.Application.Economy;

/// <summary>
/// Bảng công thức thưởng tập trung cho toàn hệ thống, đọc được từ AppSetting (key: "economyFormulas").
/// Mọi quy tắc kiếm xu/kim cương đều có trần theo ngày để chống farm.
/// Kim cương (Gem) chỉ kiếm qua thành tích, mốc streak hoặc sự kiện - không bán tiền thật ở giai đoạn này.
/// </summary>
public sealed record EconomyFormulaSettings
{
    public const string AppSettingKey = "economyFormulas";

    public int LessonPassCoins { get; init; } = 10;
    public int PerfectLessonBonusCoins { get; init; } = 5;
    public int DailyGoalCoins { get; init; } = 15;
    public int DailyCoinEarnCap { get; init; } = 120;

    public int StreakMilestoneCoins { get; init; } = 20;
    public int StreakMilestoneGems { get; init; } = 5;
    public int AchievementUnlockGems { get; init; } = 5;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public static EconomyFormulaSettings Default { get; } = new();

    public static EconomyFormulaSettings FromJsonOrDefault(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return Default;
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<EconomyFormulaSettings>(json, JsonOptions);
            if (parsed is null)
            {
                return Default;
            }

            return parsed with
            {
                LessonPassCoins = Math.Max(0, parsed.LessonPassCoins),
                PerfectLessonBonusCoins = Math.Max(0, parsed.PerfectLessonBonusCoins),
                DailyGoalCoins = Math.Max(0, parsed.DailyGoalCoins),
                DailyCoinEarnCap = Math.Max(10, parsed.DailyCoinEarnCap),
                StreakMilestoneCoins = Math.Max(0, parsed.StreakMilestoneCoins),
                StreakMilestoneGems = Math.Max(0, parsed.StreakMilestoneGems),
                AchievementUnlockGems = Math.Max(0, parsed.AchievementUnlockGems)
            };
        }
        catch (JsonException)
        {
            return Default;
        }
    }
}

public sealed record LessonCoinRewardResult(
    int CoinsAwarded,
    int BaseCoins,
    int PerfectBonusCoins,
    bool HitDailyCoinCap);

/// <summary>
/// Bộ tính thưởng kinh tế thuần Application (dùng chung cho dự đoán tạm offline và tính nguồn sự thật server).
/// </summary>
public static class EconomyRewardCalculator
{
    public static LessonCoinRewardResult CalculateLessonCoins(
        bool isPassed,
        int totalQuestions,
        int correctCount,
        int coinsAlreadyEarnedToday,
        EconomyFormulaSettings? settings = null)
    {
        var cfg = settings ?? EconomyFormulaSettings.Default;
        if (!isPassed || totalQuestions <= 0)
        {
            return new LessonCoinRewardResult(0, 0, 0, false);
        }

        bool isPerfect = correctCount >= totalQuestions;
        int baseCoins = cfg.LessonPassCoins;
        int perfectBonus = isPerfect ? cfg.PerfectLessonBonusCoins : 0;
        int rawTotal = baseCoins + perfectBonus;

        int remainingCap = Math.Max(0, cfg.DailyCoinEarnCap - Math.Max(0, coinsAlreadyEarnedToday));
        int awarded = Math.Min(rawTotal, remainingCap);
        bool hitCap = awarded < rawTotal;

        return new LessonCoinRewardResult(awarded, baseCoins, perfectBonus, hitCap);
    }

    public static bool IsGemStreakMilestone(int streakDays) =>
        streakDays is 3 or 7 or 14 or 30 or 50 or 100 or 365 ||
        (streakDays > 30 && streakDays % 30 == 0);
}
