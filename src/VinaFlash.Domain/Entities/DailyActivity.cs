using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Tổng hợp hoạt động học tập theo từng ngày địa phương của người dùng (phục vụ biểu đồ, DAU/WAU/MAU và bảng xếp hạng tuần).
/// </summary>
public class DailyActivity : BaseEntity
{
    public Guid UserId { get; set; }
    public DateOnly ActivityDateLocal { get; set; }
    public int XpEarned { get; set; }
    public int LessonsCompleted { get; set; }
    public int CardsReviewed { get; set; }
}
