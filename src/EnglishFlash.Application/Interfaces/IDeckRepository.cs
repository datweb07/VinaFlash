using EnglishFlash.Domain.Entities;

namespace EnglishFlash.Application.Interfaces;

public interface IDeckRepository
{
    Task<IReadOnlyList<Deck>> GetAllAsync(CancellationToken ct = default);
    Task<Deck?> GetByIdAsync(Guid id, CancellationToken ct = default);
    Task AddAsync(Deck deck, CancellationToken ct = default);
    Task UpdateAsync(Deck deck, CancellationToken ct = default);
    Task SoftDeleteAsync(Guid id, CancellationToken ct = default);
    Task<IReadOnlyList<Deck>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default);
}
