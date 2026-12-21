using Microsoft.AspNetCore.Identity;

namespace VinaFlash.Infrastructure.Server.Identity;

/// <summary>
/// Người dùng hệ thống mở rộng từ IdentityUser&lt;Guid&gt; để đồng bộ khóa chính Guid toàn dự án.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public bool IsLocked { get; set; }
    public DateTime? LastActiveAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
