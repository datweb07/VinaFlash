using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Phiên hội thoại nhập vai cùng AI Gia sư (feature flag mặc định TẮT).
/// </summary>
public sealed class AiTutorSession : BaseEntity
{
    public Guid UserId { get; set; }
    public string ScenarioCode { get; set; } = string.Empty;
    public string ScenarioTitle { get; set; } = string.Empty;
    public string PersonaName { get; set; } = string.Empty;
    public string CefrLevel { get; set; } = "A2";
    public AiTutorSessionStatus Status { get; set; } = AiTutorSessionStatus.Active;
    public int TurnCount { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public DateTime? CompletedAtUtc { get; set; }

    public ICollection<AiTutorMessage> Messages { get; set; } = new List<AiTutorMessage>();
}
