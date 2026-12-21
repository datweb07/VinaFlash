using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public class Course : BaseEntity
{
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Level { get; set; } = "Beginner";
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public int SortOrder { get; set; }
    public string? CoverImageUrl { get; set; }

    public ICollection<Unit> Units { get; set; } = new List<Unit>();
}
