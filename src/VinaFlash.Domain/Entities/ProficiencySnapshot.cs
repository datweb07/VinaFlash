using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Bản ghi lịch sử điểm trình độ 5 kỹ năng (Nghe / Nói / Đọc / Viết / Từ vựng) để vẽ biểu đồ Radar & tiến bộ theo thời gian.
/// </summary>
public sealed class ProficiencySnapshot : BaseEntity
{
    public Guid UserId { get; set; }
    public DateTime RecordedAtUtc { get; set; }
    public string Source { get; set; } = "AutoEstimate";

    public int ListeningScore { get; set; }
    public int SpeakingScore { get; set; }
    public int ReadingScore { get; set; }
    public int WritingScore { get; set; }
    public int VocabularyScore { get; set; }

    public int OverallScore { get; set; }
    public CefrLevel EstimatedCefr { get; set; } = CefrLevel.A1;
}
