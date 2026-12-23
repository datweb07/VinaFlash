using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Định nghĩa nhiệm vụ theo chu kỳ Hằng ngày / Hằng tuần / Hằng tháng.
/// Người học bấm nút "Nhận thưởng" (Claim) thay vì cộng tự động để phát hiệu ứng ăn mừng GĐ1.
/// </summary>
public sealed class QuestDefinition : BaseEntity
{
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public QuestPeriod Period { get; set; }
    public AchievementRuleType RuleType { get; set; }
    public int TargetValue { get; set; }

    public int RewardCoins { get; set; }
    public int RewardGems { get; set; }
    public string? RewardItemCode { get; set; }

    public bool IsActive { get; set; } = true;
    public int SortOrder { get; set; }
}
