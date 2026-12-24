using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Bảng gắn thẻ mở rộng 1-1 cho <see cref="Exercise"/> hiện có (tái sử dụng ngân hàng câu hỏi thay vì nhân bản bảng).
/// Hỗ trợ lọc theo kỹ năng, cấp CEFR, chủ đề và thẻ giải thích ngữ pháp ngắn (Anh-Việt) trước khi làm bài.
/// </summary>
public sealed class ExerciseTag : BaseEntity
{
    public Guid ExerciseId { get; set; }
    public Exercise? Exercise { get; set; }

    public SkillType Skill { get; set; }
    public CefrLevel CefrLevel { get; set; } = CefrLevel.A1;
    public string Topic { get; set; } = "Giao tiếp cơ bản";

    public string? GrammarNoteTitle { get; set; }
    public string? GrammarNoteBody { get; set; }
    public string? GrammarExampleEn { get; set; }
    public string? GrammarExampleVi { get; set; }
}
