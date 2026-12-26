using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Bình năng lượng của một người. Số dư chỉ đổi kèm một dòng <see cref="EnergyTransaction"/>.</summary>
public sealed class EnergyAccount : BaseEntity
{
    public Guid UserId { get; set; }
    public int Balance { get; set; }

    /// <summary>Ngày (theo múi giờ người học) đã được đầy lại. Chỉ tiến, không lùi, nên đổi múi giờ không được thêm lượt.</summary>
    public DateOnly RefilledOn { get; set; }

    /// <summary>Tới lúc này thì học thoải mái: 3 ngày cho người mới, 7 ngày cho người đã dùng từ trước.</summary>
    public DateTime? WelcomeUntilUtc { get; set; }

    public int RowVersion { get; set; }
}
