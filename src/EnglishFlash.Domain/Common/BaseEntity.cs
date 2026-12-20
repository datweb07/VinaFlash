namespace EnglishFlash.Domain.Common;

/// <summary>
/// Lớp cơ sở chung cho mọi entity hỗ trợ đồng bộ offline-first.
/// Dùng Guid để client tự sinh ID khi offline; UpdatedAt (UTC) và IsDeleted hỗ trợ sync pull/push.
/// </summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public bool IsDeleted { get; set; }

    public void MarkUpdated(DateTime? utcNow = null)
    {
        UpdatedAt = utcNow ?? DateTime.UtcNow;
    }

    public void SoftDelete(DateTime? utcNow = null)
    {
        IsDeleted = true;
        UpdatedAt = utcNow ?? DateTime.UtcNow;
    }
}
