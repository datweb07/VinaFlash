using EnglishFlash.Domain.Entities;

namespace EnglishFlash.Application.Interfaces;

public interface IReviewLogRepository
{
    Task AddAsync(ReviewLog log, CancellationToken ct = default);
    Task<IReadOnlyList<ReviewLog>> GetAllAsync(CancellationToken ct = default);
    Task<IReadOnlyList<ReviewLog>> GetByDateRangeAsync(DateTime fromUtc, DateTime toUtc, CancellationToken ct = default);
    Task<int> CountNewCardsReviewedTodayAsync(Guid deckId, DateTime utcNow, CancellationToken ct = default);
    Task<IReadOnlyList<ReviewLog>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default);
}
