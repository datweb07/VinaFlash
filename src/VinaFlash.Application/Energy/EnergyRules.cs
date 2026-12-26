using System.Text.Json;

namespace VinaFlash.Application.Energy;

/// <summary>Mọi con số của năng lượng, sửa được ở trang quản trị (AppSetting "energyRules") mà không cần cập nhật app.</summary>
public sealed record EnergyRules
{
    public const string SettingKey = "energyRules";

    /// <summary>Công tắc tổng. Tắt thì không ai bị trừ và app ẩn bình năng lượng.</summary>
    public bool Enabled { get; init; } = true;
    public int Max { get; init; } = 30;
    public int LessonCost { get; init; } = 15;

    public int PracticeReward { get; init; } = 5;

    /// <summary>Ôn tập là đường nhận miễn phí duy nhất, nên một ngày đủ cho thêm hai bài.</summary>
    public int PracticeRewardsPerDay { get; init; } = 6;

    /// <summary>Mỗi câu đúng liên tiếp từ câu thứ ba có từng này phần trăm cơ hội được tặng 1 đến 3.</summary>
    public int ComboChancePercent { get; init; } = 12;
    public int ComboMaxPerLesson { get; init; } = 5;
    public int ComboMaxPerDay { get; init; } = 10;

    /// <summary>Một ngày học hai bài và đạt mục tiêu được khoảng 45 xu.</summary>
    public int RefillCoins { get; init; } = 45;
    public int RefillGems { get; init; } = 8;
    public int RefillsPerDay { get; init; } = 3;

    public int NewcomerDays { get; init; } = 3;
    public int VeteranDays { get; init; } = 7;

    public static EnergyRules Default { get; } = new();

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    /// <summary>Cấu hình hỏng thì dùng mặc định; số vô lý thì kéo về khoảng an toàn.</summary>
    public static EnergyRules Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Default;
        try
        {
            return (JsonSerializer.Deserialize<EnergyRules>(json, Json) ?? Default).Safe();
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public EnergyRules Safe()
    {
        int max = Math.Clamp(Max, 1, 1000);
        return this with
        {
            Max = max,
            // Một bài không bao giờ đắt hơn cả bình, nếu không thì không ai học được
            LessonCost = Math.Clamp(LessonCost, 0, max),
            PracticeReward = Math.Clamp(PracticeReward, 0, max),
            PracticeRewardsPerDay = Math.Clamp(PracticeRewardsPerDay, 0, 50),
            ComboChancePercent = Math.Clamp(ComboChancePercent, 0, 100),
            ComboMaxPerLesson = Math.Clamp(ComboMaxPerLesson, 0, max),
            ComboMaxPerDay = Math.Clamp(ComboMaxPerDay, 0, 1000),
            RefillCoins = Math.Clamp(RefillCoins, 0, 100_000),
            RefillGems = Math.Clamp(RefillGems, 0, 100_000),
            RefillsPerDay = Math.Clamp(RefillsPerDay, 0, 50),
            NewcomerDays = Math.Clamp(NewcomerDays, 0, 365),
            VeteranDays = Math.Clamp(VeteranDays, 0, 365)
        };
    }
}
