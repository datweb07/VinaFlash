using EnglishFlash.Domain.Common;
using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Domain.Entities;

/// <summary>
/// Lịch sử bất biến của từng lượt ôn tập, dùng cho thống kê (streak, tỷ lệ nhớ, biểu đồ).
/// </summary>
public class ReviewLog : BaseEntity
{
    public Guid CardId { get; set; }
    public Card? Card { get; set; }

    public Guid? UserId { get; set; }

    public ReviewRating Rating { get; set; }
    public int PreviousIntervalDays { get; set; }
    public int NewIntervalDays { get; set; }
    public double NewEaseFactor { get; set; }
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;
}
