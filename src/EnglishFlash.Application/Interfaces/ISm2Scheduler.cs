using EnglishFlash.Application.DTOs;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Application.Interfaces;

public interface ISm2Scheduler
{
    Sm2CalculationResult Calculate(
        int currentRepetition,
        int currentIntervalDays,
        double currentEaseFactor,
        ReviewRating rating,
        DateTime utcNow);

    ReviewLog ApplyReview(
        Card card,
        ReviewRating rating,
        DateTime utcNow,
        Guid? userId = null);
}
