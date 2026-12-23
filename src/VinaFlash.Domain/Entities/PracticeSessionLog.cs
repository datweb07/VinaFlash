using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Lưu lịch sử phiên tự luyện tập (idempotent theo Id do client sinh) để áp trần XP/Xu chống farm và phân tích kỹ năng yếu.
/// </summary>
public sealed class PracticeSessionLog : BaseEntity
{
    public Guid UserId { get; set; }
    public PracticeMode Mode { get; set; }
    public SkillType? Skill { get; set; }
    public string? Topic { get; set; }

    public int DurationMinutes { get; set; }
    public int TotalQuestions { get; set; }
    public int CorrectCount { get; set; }
    public int XpAwarded { get; set; }
    public int CoinsAwarded { get; set; }
    public DateTime CompletedAtUtc { get; set; } = DateTime.UtcNow;
}
