using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Infrastructure.Local.Persistence.Models;

namespace EnglishFlash.Infrastructure.Local.Repositories;

public sealed class SqliteDeckRepository : IDeckRepository
{
    private readonly LocalDbContext _dbContext;
    private readonly IDateTimeProvider _clock;

    public SqliteDeckRepository(LocalDbContext dbContext, IDateTimeProvider clock)
    {
        _dbContext = dbContext;
        _clock = clock;
    }

    public async Task<IReadOnlyList<Deck>> GetAllAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var records = await conn.Table<DeckRecord>()
            .Where(d => !d.IsDeleted)
            .OrderByDescending(d => d.UpdatedAt)
            .ToListAsync()
            .ConfigureAwait(false);

        return records.Select(r => r.ToDomain()).ToList();
    }

    public async Task<Deck?> GetByIdAsync(Guid id, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = await conn.Table<DeckRecord>()
            .Where(d => d.Id == id && !d.IsDeleted)
            .FirstOrDefaultAsync()
            .ConfigureAwait(false);

        return record?.ToDomain();
    }

    public async Task AddAsync(Deck deck, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(DeckRecord.FromDomain(deck)).ConfigureAwait(false);
    }

    public async Task UpdateAsync(Deck deck, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(deck);
        deck.MarkUpdated(_clock.UtcNow);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(DeckRecord.FromDomain(deck)).ConfigureAwait(false);
    }

    public async Task SoftDeleteAsync(Guid id, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var record = await conn.FindAsync<DeckRecord>(id).ConfigureAwait(false);
        if (record is null)
        {
            return;
        }

        var now = _clock.UtcNow;
        record.IsDeleted = true;
        record.UpdatedAt = now;
        await conn.UpdateAsync(record).ConfigureAwait(false);

        // Xóa mềm luôn các thẻ thuộc bộ thẻ này để giữ toàn vẹn dữ liệu khi sync
        var cards = await conn.Table<CardRecord>()
            .Where(c => c.DeckId == id && !c.IsDeleted)
            .ToListAsync()
            .ConfigureAwait(false);

        foreach (var card in cards)
        {
            card.IsDeleted = true;
            card.UpdatedAt = now;
        }

        if (cards.Count > 0)
        {
            await conn.UpdateAllAsync(cards).ConfigureAwait(false);
        }
    }

    public async Task<IReadOnlyList<Deck>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var query = conn.Table<DeckRecord>();

        if (sinceUtc.HasValue)
        {
            var threshold = sinceUtc.Value.ToUniversalTime();
            query = query.Where(d => d.UpdatedAt > threshold);
        }

        var records = await query.OrderBy(d => d.UpdatedAt).ToListAsync().ConfigureAwait(false);
        return records.Select(r => r.ToDomain()).ToList();
    }
}
