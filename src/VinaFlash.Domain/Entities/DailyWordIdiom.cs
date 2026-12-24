using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// "Từ của ngày" và "Thành ngữ" hằng ngày (GĐ13).
/// </summary>
public sealed class DailyWordIdiom : BaseEntity
{
    public DateOnly FeatureDate { get; set; }
    public bool IsIdiom { get; set; }
    public string Expression { get; set; } = string.Empty;
    public string Ipa { get; set; } = string.Empty;
    public string MeaningVi { get; set; } = string.Empty;
    public string ExampleEn { get; set; } = string.Empty;
    public string ExampleVi { get; set; } = string.Empty;
    public string? UsageTipVi { get; set; }
    public CefrLevel CefrLevel { get; set; } = CefrLevel.A2;
}
