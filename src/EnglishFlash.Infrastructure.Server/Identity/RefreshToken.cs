namespace EnglishFlash.Infrastructure.Server.Identity;

/// <summary>
/// Lưu Refresh Token dạng băm SHA-256 (không bao giờ lưu plain token trong DB)
/// hỗ trợ xoay vòng token (Rotation) và phát hiện tái sử dụng token bị đánh cắp.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public AppUser? User { get; set; }

    public string TokenHash { get; set; } = string.Empty;
    public DateTime ExpiresAt { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? RevokedAt { get; set; }
    public string? ReplacedByTokenHash { get; set; }

    public bool IsRevoked => RevokedAt.HasValue;
    public bool IsExpired(DateTime utcNow) => ExpiresAt <= utcNow;
    public bool IsActive(DateTime utcNow) => !IsRevoked && !IsExpired(utcNow);
}
