using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Một lần dùng quyền lợi có giới hạn, ví dụ sửa chuỗi ngày. Khóa duy nhất giữ cho không dùng quá số lần.</summary>
public sealed class PlanUsage : BaseEntity
{
    public Guid UserId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string UniqueKey { get; set; } = string.Empty;
    public string? Detail { get; set; }
}
