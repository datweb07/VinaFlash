using SQLite;

namespace VinaFlash.Infrastructure.Local.Persistence.Models;

/// <summary>
/// Bảng SQLite lưu các sự kiện thưởng chưa hiển thị xong để không bị mất khi ứng dụng đóng đột ngột.
/// </summary>
[Table("PendingRewards")]
public sealed class PendingRewardRecord
{
    [PrimaryKey]
    public Guid Id { get; set; }

    public int Type { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Subtitle { get; set; }
    public int Amount { get; set; }
    public string? BadgeOrItemCode { get; set; }
    public string? IconKey { get; set; }

    [Indexed]
    public int Priority { get; set; }

    public string? MergeKey { get; set; }
    public bool IsProvisional { get; set; }

    [Indexed]
    public DateTime CreatedAtUtc { get; set; }

    public string? MetadataJson { get; set; }
}
