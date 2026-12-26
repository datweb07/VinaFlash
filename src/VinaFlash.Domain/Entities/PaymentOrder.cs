using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>Đơn mua kim cương hoặc gói Pro, Max. Trạng thái chỉ đổi qua PaymentRules.Move để không có đường tắt nào tới Paid.</summary>
public sealed class PaymentOrder : BaseEntity
{
    /// <summary>Nội dung chuyển khoản để nhận ra đơn, ví dụ VF7K2M9QXH4T.</summary>
    public string Code { get; set; } = string.Empty;
    public Guid UserId { get; set; }
    public Guid PackageId { get; set; }

    // Bản chụp lúc tạo đơn: quản trị viên sửa gói sau đó thì đơn cũ vẫn giữ nguyên giá
    public string PackageName { get; set; } = string.Empty;
    public int AmountVnd { get; set; }
    public int Gems { get; set; }
    public ProductKind Kind { get; set; }
    public PlanTier Tier { get; set; }
    public int DurationDays { get; set; }

    public PaymentOrderStatus Status { get; set; }
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? PaidAtUtc { get; set; }

    /// <summary>Tổng tiền thật đã vào cho đơn này.</summary>
    public long ReceivedVnd { get; set; }

    public string IdempotencyKey { get; set; } = string.Empty;

    /// <summary>Lần gần nhất hỏi SePay cho riêng đơn này, để không hỏi dồn dập.</summary>
    public DateTime? LastCheckedAtUtc { get; set; }
    public DateTime? ReceiptSentAtUtc { get; set; }
    public DateTime? RefundedAtUtc { get; set; }

    /// <summary>Số kim cương đã thu hồi khi hoàn tiền; ít hơn Gems nếu người dùng đã tiêu.</summary>
    public int GemsRevoked { get; set; }
    public string? AdminNote { get; set; }
}
