using EnglishFlash.Domain.Common;

namespace EnglishFlash.Domain.Entities;

/// <summary>
/// Thẻ từ vựng tiếng Anh kèm trạng thái lặp lại ngắt quãng SM-2.
/// </summary>
public class Card : BaseEntity
{
    public const double DefaultEaseFactor = 2.5;
    public const double MinEaseFactor = 1.3;

    public Guid DeckId { get; set; }
    public Deck? Deck { get; set; }

    public string FrontText { get; set; } = string.Empty;
    public string BackText { get; set; } = string.Empty;
    public string? Phonetic { get; set; }
    public string? ExampleSentence { get; set; }
    public string? Notes { get; set; }

    // --- Trạng thái thuật toán SM-2 ---
    public int RepetitionCount { get; set; }
    public int IntervalDays { get; set; }
    public double EaseFactor { get; set; } = DefaultEaseFactor;
    public DateTime? NextReviewAt { get; set; }
    public DateTime? LastReviewedAt { get; set; }

    public ICollection<ReviewLog> ReviewLogs { get; set; } = new List<ReviewLog>();

    /// <summary>
    /// Thẻ mới là thẻ chưa từng được ôn tập lần nào.
    /// </summary>
    public bool IsNew => RepetitionCount == 0 && LastReviewedAt is null;

    /// <summary>
    /// Thẻ đến hạn ôn tập tại thời điểm utcNow.
    /// </summary>
    public bool IsDue(DateTime utcNow) =>
        !IsNew && NextReviewAt.HasValue && NextReviewAt.Value <= utcNow;
}
