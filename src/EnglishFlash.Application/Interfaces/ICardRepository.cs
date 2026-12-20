using EnglishFlash.Domain.Entities;

namespace EnglishFlash.Application.Interfaces;

public interface ICardRepository
{
    Task<IReadOnlyList<Card>> GetByDeckIdAsync(Guid deckId, CancellationToken ct = default);
    Task<Card?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Card card, CancellationToken ct = default);
    Task AddRangeAsync(IEnumerable<Card> cards, CancellationToken ct = default);
    Task UpdateAsync(Card card, CancellationToken ct = default);
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Card>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default);
}
