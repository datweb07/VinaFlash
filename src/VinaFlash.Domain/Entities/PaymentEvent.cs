using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Một khoản tiền vào do SePay báo. Không bao giờ lưu số dư tài khoản (accumulated).</summary>
public sealed class PaymentEvent : BaseEntity
{
    /// <summary>Mã SePay. Webhook dùng số, API giao dịch dùng UUID, nên thêm tiền tố nguồn.</summary>
    public string SepayId { get; set; } = string.Empty;

    /// <summary>Dấu vân tay của chính khoản tiền, giống nhau dù tới từ webhook hay đối soát.</summary>
    public string Fingerprint { get; set; } = string.Empty;

    public PaymentEventSource Source { get; set; }
    public string Gateway { get; set; } = string.Empty;
    public DateTime TransferredAtUtc { get; set; }
    public long AmountVnd { get; set; }
    public string Content { get; set; } = string.Empty;
    public string ReferenceCode { get; set; } = string.Empty;

    public Guid? OrderId { get; set; }
    public PaymentOrder? Order { get; set; }
    public PaymentEventOutcome Outcome { get; set; }

    /// <summary>Đang chờ quản trị viên xem.</summary>
    public bool NeedsAttention { get; set; }
    public DateTime? ResolvedAtUtc { get; set; }
    public string? ResolutionNote { get; set; }
}
