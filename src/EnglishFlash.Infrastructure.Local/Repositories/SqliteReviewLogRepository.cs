using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Infrastructure.Local.Persistence.Models;

namespace EnglishFlash.Infrastructure.Local.Repositories;

public sealed class SqliteReviewLogRepository : IReviewLogRepository
{
    private readonly LocalDbContext _dbContext;

    public SqliteReviewLogRepository(LocalDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ReviewLog log, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(log);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(ReviewLogRecord.FromDomain(log)).ConfigureAwait(false);
    }

    public async Task<IReadOnlyList<ReviewLog>> GetAllAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var records = await conn.Table<ReviewLogRecord>()
            .Where(l => !l.IsDeleted)
            .OrderByDescending(l => l.ReviewedAt)
            .ToListAsync()
            .ConfigureAwait(false);

        return records.Select(r => r.ToDomain()).ToList();
    }

    public async Task<IReadOnlyList<ReviewLog>> GetByDateRangeAsync(
        DateTime fromUtc,
        DateTime toUtc,
        CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var from = fromUtc.ToUniversalTime();
        var to = toUtc.ToUniversalTime();

        var records = await conn.Table<ReviewLogRecord>()
            .Where(l => !l.IsDeleted && l.ReviewedAt >= from && l.ReviewedAt <= to)
            .OrderBy(l => l.ReviewedAt)
            .ToListAsync()
            .ConfigureAwait(false);

        return records.Select(r => r.ToDomain()).ToList();
    }

    public async Task<int> CountNewCardsReviewedTodayAsync(
        Guid deckId,
        DateTime utcNow,
        CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var startOfDay = new DateTime(utcNow.Year, utcNow.Month, utcNow.Day, 0, 0, 0, DateTimeKind.Utc);
        var endOfDay = startOfDay.AddDays(1);

        // Lấy danh sách CardId thuộc deckId
        var deckCardIds = (await conn.Table<CardRecord>()
                .Where(c => c.DeckId == deckId && !c.IsDeleted)
                .ToListAsync()
                .ConfigureAwait(false))
            .Select(c => c.Id)
            .ToHashSet();

        if (deckCardIds.Count == 0)
        {
            return 0;
        }

        // Thẻ mới học lần đầu trong ngày có PreviousIntervalDays == 0
        var todayLogs = await conn.Table<ReviewLogRecord>()
            .Where(l => !l.IsDeleted
                        && l.ReviewedAt >= startOfDay
                        && l.ReviewedAt < endOfDay
                        && l.PreviousIntervalDays == 0)
            .ToListAsync()
            .ConfigureAwait(false);

        return todayLogs
            .Where(l => deckCardIds.Contains(l.CardId))
            .Select(l => l.CardId)
            .Distinct()
            .Count();
    }

    public async Task<IReadOnlyList<ReviewLog>> GetUpdatedSinceAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var query = conn.Table<ReviewLogRecord>();

        if (sinceUtc.HasValue)
        {
            var threshold = sinceUtc.Value.ToUniversalTime();
            query = query.Where(l => l.UpdatedAt > threshold);
        }

        var records = await query.OrderBy(l => l.UpdatedAt).ToListAsync().ConfigureAwait(false);
        return records.Select(r => r.ToDomain()).ToList();
    }
}
