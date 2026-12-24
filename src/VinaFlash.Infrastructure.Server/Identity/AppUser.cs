using Microsoft.AspNetCore.Identity;

namespace VinaFlash.Infrastructure.Server.Identity;

/// <summary>
/// Người dùng hệ thống mở rộng từ IdentityUser&lt;Guid&gt; để đồng bộ khóa chính Guid toàn dự án.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    /// <summary>Khóa vô thời hạn do quản trị viên đặt. Khóa có thời hạn (khi xử lý báo cáo) dùng LockoutEnd.</summary>
    public bool IsLocked { get; set; }
    public DateTime? LastActiveAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gồm cả khóa vô thời hạn lẫn khóa có thời hạn. Luôn dùng hàm này thay vì chỉ xem IsLocked.</summary>
    public bool IsLockedNow() => IsLocked || LockoutEnd > DateTimeOffset.UtcNow;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
