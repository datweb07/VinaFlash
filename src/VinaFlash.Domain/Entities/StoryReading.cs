using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Bài hội thoại hoặc câu chuyện ngắn có audio/TTS, chạm-để-dịch và câu hỏi đọc hiểu (GĐ13).
/// </summary>
public sealed class StoryReading : BaseEntity
{
    public string Slug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Subtitle { get; set; } = string.Empty;
    public CefrLevel CefrLevel { get; set; } = CefrLevel.A1;
    public string Topic { get; set; } = "Giao tiếp";
    public bool IsDialogue { get; set; } = true;

    public string LinesJson { get; set; } = "[]";
    public string QuestionsJson { get; set; } = "[]";

    public int EstimatedMinutes { get; set; } = 3;
    public long EstimatedBytes { get; set; } = 18_000;
    public bool IsPublished { get; set; } = true;
}
