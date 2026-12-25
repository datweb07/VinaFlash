namespace VinaFlash.Domain.Enums;

/// <summary>Lưu xuống database theo số: chỉ thêm vào cuối, không đổi thứ tự.</summary>
public enum PaymentOrderStatus
{
    Pending = 0,
    Paid = 1,
    Expired = 2,
    Cancelled = 3,
    Underpaid = 4,
    NeedsReview = 5,
    Refunded = 6
}

public enum PaymentEventOutcome
{
    /// <summary>Đủ tiền, đã cộng kim cương.</summary>
    Credited = 0,
    /// <summary>Đã cộng đúng gói, phần thừa chờ quản trị viên xem.</summary>
    Overpaid = 1,
    Underpaid = 2,
    /// <summary>Đơn đã trả rồi mà tiền còn vào tiếp. Không cộng thêm.</summary>
    DuplicatePayment = 3,
    /// <summary>Không tìm thấy đơn theo nội dung chuyển khoản.</summary>
    Unmatched = 4,
    NeedsReview = 5
}

public enum PaymentEventSource
{
    Webhook = 0,
    Reconciliation = 1
}
