using Microsoft.AspNetCore.Identity;

namespace EnglishFlash.Infrastructure.Server.Identity;

/// <summary>
/// Người dùng hệ thống mở rộng từ IdentityUser&lt;Guid&gt; để đồng bộ khóa chính Guid toàn dự án.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public ICollection<RefreshToken> RefreshTokens { get; set; } = new List<RefreshToken>();
}
