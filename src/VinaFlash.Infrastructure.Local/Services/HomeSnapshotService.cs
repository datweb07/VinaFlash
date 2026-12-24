using System.Text.Json;
using SQLite;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Local.Persistence;

namespace VinaFlash.Infrastructure.Local.Services;

public sealed class HomeSnapshotService(
    LocalDbContext dbContext,
    IApiClient api,
    ITokenStorageService tokens,
    IDateTimeProvider clock) : IHomeSnapshotService
{
    private readonly SemaphoreSlim _gate = new(1, 1);

    public event EventHandler<HomeDto?>? Changed;

    public async Task<HomeDto?> GetCachedAsync(CancellationToken ct = default) =>
        Read(await FindAsync(ct).ConfigureAwait(false));

    public async Task<HomeDto?> RefreshAsync(bool force = false, CancellationToken ct = default)
    {
        await _gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var record = await FindAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(await tokens.GetAccessTokenAsync().ConfigureAwait(false)))
            {
                return null;
            }

            if (!force && !HomeRefreshPolicy.IsStale(record?.FetchedAtUtc, clock.UtcNow))
            {
                return Read(record);
            }

            var result = await api.GetHomeAsync(ct).ConfigureAwait(false);
            if (!result.IsSuccess || result.Value is null)
            {
                return Read(record);
            }

            var conn = await dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
            await conn.InsertOrReplaceAsync(new HomeCacheRecord
            {
                Id = 1,
                Json = JsonSerializer.Serialize(result.Value),
                FetchedAtUtc = clock.UtcNow
            }).ConfigureAwait(false);
            Changed?.Invoke(this, result.Value);
            return result.Value;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task ClearAsync(CancellationToken ct = default)
    {
        var conn = await dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        await conn.DeleteAllAsync<HomeCacheRecord>().ConfigureAwait(false);
        Changed?.Invoke(this, null);
    }

    private async Task<HomeCacheRecord?> FindAsync(CancellationToken ct)
    {
        var conn = await dbContext.GetConnectionAsync(ct).ConfigureAwait(false);
        return await conn.FindAsync<HomeCacheRecord>(1).ConfigureAwait(false);
    }

    private static HomeDto? Read(HomeCacheRecord? record)
    {
        if (record is null) return null;
        try
        {
            return JsonSerializer.Deserialize<HomeDto>(record.Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public sealed class HomeCacheRecord
{
    [PrimaryKey]
    public int Id { get; set; }
    public string Json { get; set; } = string.Empty;
    public DateTime FetchedAtUtc { get; set; }
}
