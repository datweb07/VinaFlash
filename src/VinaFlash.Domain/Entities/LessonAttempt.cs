using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Lượt hoàn thành bài học. Id do client tự sinh (Guid) để đảm bảo idempotent khi retry hoặc sync offline.
/// </summary>
public class LessonAttempt : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }

    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int WrongCount { get; set; }
    public int DurationSeconds { get; set; }

    /// <summary>Số câu luyện nói đọc đạt bằng micro (gõ tay hoặc bỏ qua không tính).</summary>
    public int SpokenCount { get; set; }
    public int XpAwarded { get; set; }
    public bool IsPassed { get; set; }
    public DateTime CompletedAt { get; set; } = DateTime.UtcNow;
}
