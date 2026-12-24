using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Mã 6 số đặt lại mật khẩu. Chỉ lưu dạng băm; dùng một lần, hết hạn sau 15 phút.</summary>
public sealed class PasswordResetCode : BaseEntity
{
    public Guid UserId { get; set; }
    public string CodeHash { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public int Attempts { get; set; }
    public DateTime? UsedAtUtc { get; set; }
}
