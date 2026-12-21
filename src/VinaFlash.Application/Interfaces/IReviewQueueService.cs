using VinaFlash.Application.DTOs;
using VinaFlash.Domain.Entities;

namespace VinaFlash.Application.Interfaces;

public interface IReviewQueueService
{
    IReadOnlyList<Card> BuildDailyQueue(
        IEnumerable<Card> deckCards,
        int dailyNewCardLimit,
        int newCardsReviewedToday,
        DateTime utcNow);

    StudyStatsDto CalculateStats(
        IEnumerable<ReviewLog> logs,
        DateTime utcNow);

    IReadOnlyList<DailyActivityDto> BuildDailyActivity(
        IEnumerable<ReviewLog> logs,
        int days,
        DateTime utcNow);
}
