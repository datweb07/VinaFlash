using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Lời giải thích AI đã soạn cho một câu và một kiểu sai. Dùng chung cho mọi người nên không chứa gì về người hỏi.</summary>
public sealed class AiExplanation : BaseEntity
{
    public Guid ExerciseId { get; set; }

    /// <summary>Dấu vân tay của nội dung câu và câu trả lời: sửa câu thì tự soạn lại.</summary>
    public string ContentKey { get; set; } = string.Empty;
    public string TextVi { get; set; } = string.Empty;
    public string ProviderName { get; set; } = string.Empty;
    public int Uses { get; set; }
}
