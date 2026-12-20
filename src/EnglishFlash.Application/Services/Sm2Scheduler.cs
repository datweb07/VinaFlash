using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Application.Services;

/// <summary>
/// Cài đặt thuật toán lặp lại ngắt quãng SM-2 (SuperMemo 2) điều chỉnh theo 4 nút đánh giá kiểu Anki.
/// Dùng chung cho cả Mobile (offline) và Backend API.
/// </summary>
public sealed class Sm2Scheduler : ISm2Scheduler
{
    public Sm2CalculationResult Calculate(
        int currentRepetition,
        int currentIntervalDays,
        double currentEaseFactor,
        ReviewRating rating,
        DateTime utcNow)
    {
        if (!Enum.IsDefined(typeof(ReviewRating), rating))
        {
            throw new ArgumentOutOfRangeException(nameof(rating), rating, "Invalid review rating.");
        }

        // Chuẩn hóa đầu vào để tránh dữ liệu lỗi làm hỏng công thức
        var repetition = Math.Max(0, currentRepetition);
        var interval = Math.Max(0, currentIntervalDays);
        var easeFactor = Math.Max(Card.MinEaseFactor, currentEaseFactor);

        // Ánh xạ 4 nút đánh giá sang thang điểm chất lượng q (0..5) của SM-2:
        // Again = 1 (quên), Hard = 3 (nhớ khó), Good = 4 (nhớ tốt), Easy = 5 (rất dễ)
        int quality = rating switch
        {
            ReviewRating.Again => 1,
            ReviewRating.Hard => 3,
            ReviewRating.Good => 4,
            ReviewRating.Easy => 5,
            _ => throw new ArgumentOutOfRangeException(nameof(rating), rating, "Invalid review rating.")
        };

        // Công thức cập nhật EaseFactor chuẩn SM-2:
        // EF' = EF + (0.1 - (5 - q) * (0.08 + (5 - q) * 0.02))
        int deltaQ = 5 - quality;
        double updatedEase = easeFactor + (0.1 - deltaQ * (0.08 + deltaQ * 0.02));
        updatedEase = Math.Round(Math.Max(Card.MinEaseFactor, updatedEase), 2, MidpointRounding.AwayFromZero);

        int newRepetition;
        int newInterval;

        if (rating == ReviewRating.Again)
        {
            // Quên thẻ: reset chuỗi ôn tập về 0 và hẹn ôn lại sau 1 ngày
            newRepetition = 0;
            newInterval = 1;
        }
        else
        {
            newRepetition = repetition + 1;
            newInterval = rating switch
            {
                ReviewRating.Hard => repetition switch
                {
                    0 => 1,
                    1 => 3,
                    // Nhớ khó: tăng chậm hơn Good (hệ số 1.2) nhưng luôn tối thiểu +1 ngày
                    _ => Math.Max(interval + 1, (int)Math.Round(interval * 1.2, MidpointRounding.AwayFromZero))
                },
                ReviewRating.Good => repetition switch
                {
                    0 => 1,
                    1 => 6,
                    _ => Math.Max(1, (int)Math.Round(interval * updatedEase, MidpointRounding.AwayFromZero))
                },
                ReviewRating.Easy => repetition switch
                {
                    0 => 4,
                    1 => 8,
                    // Rất dễ: thưởng thêm hệ số 1.3 so với Good
                    _ => Math.Max(1, (int)Math.Round(interval * updatedEase * 1.3, MidpointRounding.AwayFromZero))
                },
                _ => throw new ArgumentOutOfRangeException(nameof(rating), rating, "Invalid review rating.")
            };
        }

        var nextReviewAt = utcNow.AddDays(newInterval);

        return new Sm2CalculationResult(
            RepetitionCount: newRepetition,
            IntervalDays: newInterval,
            EaseFactor: updatedEase,
            NextReviewAt: nextReviewAt);
    }

    public ReviewLog ApplyReview(
        Card card,
        ReviewRating rating,
        DateTime utcNow,
        Guid? userId = null)
    {
        ArgumentNullException.ThrowIfNull(card);

        int previousInterval = card.IntervalDays;
        var result = Calculate(
            card.RepetitionCount,
            card.IntervalDays,
            card.EaseFactor,
            rating,
            utcNow);

        card.RepetitionCount = result.RepetitionCount;
        card.IntervalDays = result.IntervalDays;
        card.EaseFactor = result.EaseFactor;
        card.LastReviewedAt = utcNow;
        card.NextReviewAt = result.NextReviewAt;
        card.MarkUpdated(utcNow);

        return new ReviewLog
        {
            CardId = card.Id,
            UserId = userId,
            Rating = rating,
            PreviousIntervalDays = previousInterval,
            NewIntervalDays = result.IntervalDays,
            NewEaseFactor = result.EaseFactor,
            ReviewedAt = utcNow,
            CreatedAt = utcNow,
            UpdatedAt = utcNow
        };
    }
}
