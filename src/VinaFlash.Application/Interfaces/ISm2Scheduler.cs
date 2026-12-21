using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Interfaces;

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
