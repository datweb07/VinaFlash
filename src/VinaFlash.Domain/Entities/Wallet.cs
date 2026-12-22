using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Ví tiền tệ theo từng người dùng (1-1 với AppUser).
/// Số dư chỉ được thay đổi thông qua sổ cái bất biến <see cref="WalletTransaction"/> trong transaction
/// kèm optimistic concurrency (<see cref="RowVersion"/>) để chống race condition.
/// </summary>
public sealed class Wallet : BaseEntity
{
    public Guid UserId { get; set; }
    public int Coins { get; set; }
    public int Gems { get; set; }

    /// <summary>
    /// Token kiểm soát đồng thời lạc quan (tăng +1 mỗi lần cập nhật số dư).
    /// </summary>
    public int RowVersion { get; set; }

    public ICollection<WalletTransaction> Transactions { get; set; } = new List<WalletTransaction>();
}
