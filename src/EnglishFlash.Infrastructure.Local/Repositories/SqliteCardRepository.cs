using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Infrastructure.Local.Persistence.Models;

namespace EnglishFlash.Infrastructure.Local.Repositories;

public sealed class SqliteCardRepository : ICardRepository
{
    private readonly LocalDbContext _dbContext;
    private readonly IDateTimeProvider _clock;

    public SqliteCardRepository(LocalDbContext dbContext, IDateTimeProvider clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<IReadOnlyList<Card>> GetByDeckIdAsync(Guid deckId, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var records = await conn.Table<CardRecord>()
            .Where(c => c.DeckId == deckId && !c.IsDeleted)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync()
            .ConfigureAwait(false);

        return records.Select(r => r.ToDomain()).ToList();
    }

    public async Task<Card?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = await conn.Table<CardRecord>()
            .Where(c => c.Id == id && !c.IsDeleted)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        return record?.ToDomain();
    }

    public async Task AddAsync(Card card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(CardRecord.FromDomain(card)).ConfigureAwait(false);
    }

    public async Task AddRangeAsync(IEnumerable<Card> cards, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(cards);
        var records = cards.Select(CardRecord.FromDomain).ToList();
        if (records.Count == 0)
        {
            return;
        }

        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.RunInTransactionAsync(syncConn =>
        {
            foreach (var record in records)
            {
                syncConn.InsertOrReplace(record);
            }
        }).ConfigureAwait(false);
    }

    public async Task UpdateAsync(Card card, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(card);
        card.MarkUpdated(_clock.UtcNow);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(CardRecord.FromDomain(card)).ConfigureAwait(false);
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = await conn.FindAsync<CardRecord>(id).ConfigureAwait(false);
        if (record is null)
        {
            return;
        }

        record.IsDeleted = true;
        record.UpdatedAt = _clock.UtcNow;
        await conn.UpdateAsync(record).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<Card>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var query = conn.Table<CardRecord>();

        if (sinceUtc.HasValue)
        {
            var threshold = sinceUtc.Value.ToUniversalTime();
            query = query.Where(c => c.UpdatedAt > threshold);
        }

        var records = await query.OrderBy(c => c.UpdatedAt).ToListAsync().ConfigureAwait(false);
        return records.Select(r => r.ToDomain()).ToList();
    }
}
