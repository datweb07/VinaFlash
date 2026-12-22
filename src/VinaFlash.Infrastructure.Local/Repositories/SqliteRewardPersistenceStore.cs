using VinaFlash.Application.Rewards;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Persistence.Models;

namespace VinaFlash.Infrastructure.Local.Repositories;

/// <summary>
/// Kho lưu trữ SQLite cho hàng đợi phần thưởng đang chờ hiển thị.
/// </summary>
public sealed class SqliteRewardPersistenceStore : IRewardPersistenceStore
{
    private readonly LocalDbContext _dbContext;

    public SqliteRewardPersistenceStore(LocalDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<IReadOnlyList<RewardEvent>> LoadPendingAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        var records = await conn.Table<PendingRewardRecord>()
            .OrderBy(r => r.Priority)
            .ThenBy(r => r.CreatedAtUtc)
            .ToListAsync()
            .ConfigureAwait(false);

        return records.Select(ToDomain).ToList();
    }

    public async Task UpsertAsync(RewardEvent rewardEvent, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.InsertOrReplaceAsync(ToRecord(rewardEvent)).ConfigureAwait(false);
    }

    public async Task RemoveAsync(Guid eventId, CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.DeleteAsync<PendingRewardRecord>(eventId).ConfigureAwait(false);
    }

    public async Task ClearAsync(CancellationToken ct = default)
    {
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.DeleteAllAsync<PendingRewardRecord>().ConfigureAwait(false);
    }

    private static PendingRewardRecord ToRecord(RewardEvent e) => new()
    {
        Id = e.Id,
        Type = (int)e.Type,
        Title = e.Title,
        Subtitle = e.Subtitle,
        Amount = e.Amount,
        BadgeOrItemCode = e.BadgeOrItemCode,
        IconKey = e.IconKey,
        Priority = e.Priority,
        MergeKey = e.MergeKey,
        IsProvisional = e.IsProvisional,
        CreatedAtUtc = e.CreatedAtUtc.Kind == DateTimeKind.Utc ? e.CreatedAtUtc : e.CreatedAtUtc.ToUniversalTime(),
        MetadataJson = e.MetadataJson
    };

    private static RewardEvent ToDomain(PendingRewardRecord r) => new()
    {
        Id = r.Id,
        Type = Enum.IsDefined(typeof(RewardEventType), r.Type)
            ? (RewardEventType)r.Type
            : RewardEventType.XpGained,
        Title = r.Title,
        Subtitle = r.Subtitle,
        Amount = r.Amount,
        BadgeOrItemCode = r.BadgeOrItemCode,
        IconKey = r.IconKey,
        Priority = r.Priority,
        MergeKey = r.MergeKey,
        IsProvisional = r.IsProvisional,
        CreatedAtUtc = DateTime.SpecifyKind(r.CreatedAtUtc, DateTimeKind.Utc),
        MetadataJson = r.MetadataJson
    };
}
