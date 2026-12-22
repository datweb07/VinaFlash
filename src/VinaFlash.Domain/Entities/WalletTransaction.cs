using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sổ cái bất biến (append-only ledger) ghi nhận mọi biến động xu/kim cương.
/// Không bao giờ sửa trực tiếp dòng đã ghi; mọi giao dịch bắt buộc có IdempotencyKey duy nhất.
/// </summary>
public sealed class WalletTransaction : BaseEntity
{
    public Guid WalletId { get; set; }
    public Wallet? Wallet { get; set; }

    public Guid UserId { get; set; }
    public CurrencyType Currency { get; set; }

    /// <summary>
    /// Số dương = cộng vào ví; số âm = trừ khỏi ví. Không bao giờ bằng 0.
    /// </summary>
    public int Amount { get; set; }

    /// <summary>
    /// Số dư ngay sau giao dịch này (phục vụ đối soát kiểm toán).
    /// </summary>
    public int BalanceAfter { get; set; }

    public WalletTransactionReason Reason { get; set; }
    public string? ReferenceId { get; set; }
    public string IdempotencyKey { get; set; } = string.Empty;
    public string? Note { get; set; }
}
