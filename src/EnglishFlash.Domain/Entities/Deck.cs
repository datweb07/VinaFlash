using EnglishFlash.Domain.Common;

namespace EnglishFlash.Domain.Entities;

/// <summary>
/// Bộ thẻ từ vựng (ví dụ: IELTS Core, TOEIC 600, Giao tiếp hằng ngày).
/// </summary>
public class Deck : BaseEntity
{
    public const int DefaultDailyNewCardLimit = 20;

    /// <summary>
    /// Null khi người dùng sử dụng hoàn toàn offline trước khi đăng nhập.
    /// </summary>
    public Guid? UserId { get; set; }

    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }

    /// <summary>
    /// Giới hạn số thẻ mới tối đa đưa vào hàng đợi ôn tập mỗi ngày.
    /// </summary>
    public int DailyNewCardLimit { get; set; } = DefaultDailyNewCardLimit;

    public ICollection<Card> Cards { get; set; } = new List<Card>();
}
