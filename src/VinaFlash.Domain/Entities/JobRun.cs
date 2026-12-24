using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Một lần chạy việc định kỳ. Dòng có trạng thái Running đồng thời là khóa: chỉ mục duy nhất trong database
/// bảo đảm mỗi việc chỉ có tối đa một lần chạy tại một thời điểm.
/// </summary>
public sealed class JobRun : BaseEntity
{
    public string JobName { get; set; } = string.Empty;
    public JobRunStatus Status { get; set; } = JobRunStatus.Running;
    public DateTime StartedAtUtc { get; set; }
    public DateTime? FinishedAtUtc { get; set; }
    public int ProcessedCount { get; set; }
    public int FailedCount { get; set; }
    public string? Summary { get; set; }
    public string? Error { get; set; }
}
