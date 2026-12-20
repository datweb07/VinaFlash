namespace EnglishFlash.Domain.Enums;

/// <summary>
/// 4 mức đánh giá sau khi lật thẻ flashcard (tương tự Anki, ánh xạ sang thuật toán SM-2).
/// </summary>
public enum ReviewRating
{
    Again = 1,
    Hard = 2,
    Good = 3,
    Easy = 4
}
