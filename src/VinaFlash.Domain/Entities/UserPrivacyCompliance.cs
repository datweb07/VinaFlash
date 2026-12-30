using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Hồ sơ tuân thủ quyền riêng tư theo Nghị định bảo vệ dữ liệu cá nhân Việt Nam:
/// cổng tuổi (bảo vệ người dưới 16 tuổi), đồng ý rõ ràng (micro/AI/analytics), và yêu cầu xóa/ẩn danh trong N ngày.
/// </summary>
public sealed class UserPrivacyCompliance : BaseEntity
{
    public Guid UserId { get; set; }
    public int? BirthYear { get; set; }
    public bool IsUnder16 { get; set; }

    public string PolicyVersionAccepted { get; set; } = string.Empty;
    public DateTime? PolicyAcceptedAtUtc { get; set; }

    public bool MicrophoneConsentGranted { get; set; }
    public bool AiTutorConsentGranted { get; set; }
    public bool AnalyticsConsentGranted { get; set; }
    /// <summary>Bản lời xin đồng ý AI mà người này đã đọc. Đổi lời thì phải hỏi lại.</summary>
    public string? AiConsentVersion { get; set; }
    /// <summary>Người học tắt trí nhớ của Bông.</summary>
    public bool AiMemoryOff { get; set; }

    public DateTime? DeletionRequestedAtUtc { get; set; }
    public DateTime? ScheduledAnonymizationAtUtc { get; set; }
    public DateTime? AnonymizedAtUtc { get; set; }
    public string? DeletionReason { get; set; }
}
