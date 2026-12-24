using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public class Lesson : BaseEntity
{
    public const int DefaultXpReward = 20;

    public Guid UnitId { get; set; }
    public Unit? Unit { get; set; }

    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public ContentStatus Status { get; set; } = ContentStatus.Draft;
    public Guid? AuthorUserId { get; set; }
    public Guid? ReviewedByUserId { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public int SortOrder { get; set; }
    public int XpReward { get; set; } = DefaultXpReward;

    /// <summary>
    /// Danh sách từ vựng trọng tâm của bài (JSON array) để cầu nối thêm vào bộ thẻ SM-2.
    /// </summary>
    public string? VocabularyJson { get; set; }

    public ICollection<Exercise> Exercises { get; set; } = new List<Exercise>();
    public ICollection<LessonAttempt> Attempts { get; set; } = new List<LessonAttempt>();
}
