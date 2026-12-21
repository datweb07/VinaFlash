using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public class Exercise : BaseEntity
{
    public Guid LessonId { get; set; }
    public Lesson? Lesson { get; set; }

    public ExerciseType Type { get; set; }
    public int SortOrder { get; set; }
    public string Prompt { get; set; } = string.Empty;
    public string? Explanation { get; set; }

    /// <summary>
    /// Cấu hình chi tiết từng loại bài tập (lưu jsonb trên PostgreSQL, TEXT trên SQLite).
    /// </summary>
    public string PayloadJson { get; set; } = "{}";
}
