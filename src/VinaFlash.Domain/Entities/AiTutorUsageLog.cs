using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sổ theo dõi hạn mức lượt dùng và chi phí ước tính theo người dùng/ngày cho AI Gia sư.
/// </summary>
public sealed class AiTutorUsageLog : BaseEntity
{
    public Guid UserId { get; set; }
    public DateOnly UsageDateUtc { get; set; }
    public int TurnsUsed { get; set; }
    public int TotalPromptTokens { get; set; }
    public int TotalCompletionTokens { get; set; }
    public decimal TotalEstimatedCostUsd { get; set; }
}
