using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

public class AppSetting : BaseEntity
{
    public string Key { get; set; } = string.Empty;
    public string ValueJson { get; set; } = "{}";
    public string? Description { get; set; }
}
