using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Từng lượt thoại trong phiên AI Gia sư, kèm JSON sửa lỗi nhẹ nhàng cuối lượt (không lưu dữ liệu nhạy cảm/ghi âm).
/// </summary>
public sealed class AiTutorMessage : BaseEntity
{
    public Guid SessionId { get; set; }
    public AiTutorSession? Session { get; set; }
    public AiTutorRole Role { get; set; } = AiTutorRole.User;
    public string Content { get; set; } = string.Empty;
    public string? GentleCorrectionJson { get; set; }
    public int PromptTokens { get; set; }
    public int CompletionTokens { get; set; }
    public decimal EstimatedCostUsd { get; set; }
    public bool UsedVoiceInput { get; set; }
    public string ProviderName { get; set; } = string.Empty;
    public string? ClientIdempotencyKey { get; set; }
}
