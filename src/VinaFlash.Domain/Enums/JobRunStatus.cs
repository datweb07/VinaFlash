namespace VinaFlash.Domain.Enums;

public enum JobRunStatus
{
    Running = 0,
    Succeeded = 1,
    /// <summary>Chạy hết nhưng có mục bị lỗi, lần sau sẽ thử lại các mục đó.</summary>
    PartiallyFailed = 2,
    Failed = 3
}
