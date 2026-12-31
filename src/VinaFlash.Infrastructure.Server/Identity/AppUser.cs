using Microsoft.AspNetCore.Identity;

namespace VinaFlash.Infrastructure.Server.Identity;

/// <summary>
/// Người dùng hệ thống mở rộng từ IdentityUser&lt;Guid&gt; để đồng bộ khóa chính Guid toàn dự án.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    /// <summary>Khóa vô thời hạn do quản trị viên đặt. Khóa có thời hạn dùng LockoutEnd.</summary>
    public bool IsLocked { get; set; }

    /// <summary>Lý do người bị khóa được đọc khi đăng nhập. Trống thì chỉ báo là bị khóa.</summary>
    public string? LockReason { get; set; }
    public DateTime? LastActiveAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    /// <summary>Gồm cả khóa vô thời hạn lẫn khóa có thời hạn. Luôn dùng hàm này thay vì chỉ xem IsLocked.</summary>
    public bool IsLockedNow(DateTimeOffset? now = null) => IsLocked || LockoutEnd > (now ?? DateTimeOffset.UtcNow);

    /// <summary>Lời báo khi đăng nhập. Lý do chỉ đưa cho người đã chứng minh được mình là chủ tài khoản.</summary>
    public string LockMessage(bool isOwner)
    {
        const int longest = 120;
        string until = !IsLocked && LockoutEnd is { } end ? $" tới ngày {end.ToOffset(TimeSpan.FromHours(7)):dd/MM/yyyy}" : string.Empty;
        string why = isOwner && LockReason?.Trim().TrimEnd('.') is { Length: > 0 } reason ? $" Lý do: {(reason.Length > longest ? reason[..longest] + "…" : reason)}." : string.Empty;
        return $"Tài khoản của bạn đã bị khóa{until}.{why} Cần hỗ trợ thì bạn gửi góp ý trên trang web nhé.";
    }

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
