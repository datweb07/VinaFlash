using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Mục từ điển Anh–Việt phục vụ tính năng chạm-để-dịch trong bài đọc & thêm nhanh vào Flashcard SM-2.
/// </summary>
public sealed class DictionaryEntry : BaseEntity
{
    public string Word { get; set; } = string.Empty;
    public string Ipa { get; set; } = string.Empty;
    public string PartOfSpeech { get; set; } = "noun";
    public string MeaningVi { get; set; } = string.Empty;
    public string? ExampleEn { get; set; }
    public string? ExampleVi { get; set; }
    public CefrLevel CefrLevel { get; set; } = CefrLevel.A1;
}
