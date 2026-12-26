using System.Text.Json;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Plans;

/// <summary>Cấu hình gói (AppSetting "planRules"). Mặc định chưa bán gì: app miễn phí hoàn toàn cho tới khi chủ dự án tự bật.</summary>
public sealed record PlanRules
{
    public const string SettingKey = "planRules";

    public bool SellPro { get; init; }
    public bool SellMax { get; init; }
    public int TrialDays { get; init; } = 7;
    public int ProRepairsPerMonth { get; init; } = 1;
    public int MaxRepairsPerMonth { get; init; } = 2;

    /// <summary>Con số này hiện nguyên trong trang bán, không ghi "không giới hạn". Chi phí ước tính ở docs/nang-cap/CHI_PHI_AI.md; đọc trước khi tăng.</summary>
    public int MaxAiTurnsPerDay { get; init; } = 20;
    public int FreeAiSessionsPerWeek { get; init; } = 1;

    /// <summary>App được dùng quyền đã lưu bao nhiêu ngày khi mất mạng.</summary>
    public int OfflineDays { get; init; } = 3;

    public bool SellsAny => SellPro || SellMax;

    public static PlanRules Default { get; } = new();

    private static readonly JsonSerializerOptions Json = new() { PropertyNameCaseInsensitive = true };

    public static PlanRules Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Default;
        try
        {
            return (JsonSerializer.Deserialize<PlanRules>(json, Json) ?? Default).Safe();
        }
        catch (JsonException)
        {
            return Default;
        }
    }

    public PlanRules Safe() => this with
    {
        TrialDays = Math.Clamp(TrialDays, 0, 60),
        ProRepairsPerMonth = Math.Clamp(ProRepairsPerMonth, 0, 10),
        MaxRepairsPerMonth = Math.Clamp(MaxRepairsPerMonth, 0, 10),
        MaxAiTurnsPerDay = Math.Clamp(MaxAiTurnsPerDay, 1, 500),
        FreeAiSessionsPerWeek = Math.Clamp(FreeAiSessionsPerWeek, 0, 7),
        OfflineDays = Math.Clamp(OfflineDays, 0, 30)
    };
}

/// <summary>Người này được làm gì. Mọi nơi hỏi theo từng quyền, không hỏi tên gói.</summary>
public sealed record Entitlements(
    PlanTier Tier,
    DateTime? EndsAtUtc,
    bool IsTrial,
    bool UnlimitedEnergy,
    bool MistakesByTopic,
    int StreakRepairsPerMonth,
    int StreakRepairsLeft,
    bool DownloadEverything,
    bool FullSkillStats,
    bool ProCosmetics,
    bool MaxCosmetics,
    bool AiExplain,
    bool AiChat,
    bool AiVoice,
    int AiTurnsPerDay,
    bool EarlyFeatures,
    DateTime ValidUntilUtc)
{
    public static Entitlements For(PlanTier tier, PlanRules rules, DateTime utcNow, DateTime? endsAtUtc = null, bool isTrial = false, int repairsUsed = 0)
    {
        bool pro = tier >= PlanTier.Pro, max = tier >= PlanTier.Max;
        int repairs = max ? rules.MaxRepairsPerMonth : pro ? rules.ProRepairsPerMonth : 0;
        var offlineUntil = utcNow.AddDays(rules.OfflineDays);
        return new Entitlements(tier, endsAtUtc, isTrial,
            UnlimitedEnergy: pro,
            MistakesByTopic: pro,
            StreakRepairsPerMonth: repairs,
            StreakRepairsLeft: Math.Max(0, repairs - repairsUsed),
            DownloadEverything: pro,
            FullSkillStats: pro,
            ProCosmetics: pro,
            MaxCosmetics: max,
            AiExplain: max,
            AiChat: max,
            AiVoice: max,
            AiTurnsPerDay: max ? rules.MaxAiTurnsPerDay : 0,
            EarlyFeatures: max,
            ValidUntilUtc: endsAtUtc is { } end && end < offlineUntil ? end : offlineUntil);
    }
}
