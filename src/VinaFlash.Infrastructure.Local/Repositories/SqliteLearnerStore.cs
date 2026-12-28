using System.Text.Json;
using SQLite;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Learner;
using VinaFlash.Application.Services;
using VinaFlash.Infrastructure.Local.Persistence;

namespace VinaFlash.Infrastructure.Local.Repositories;

[Table("LearnerItems")]
public sealed class LearnerItemRecord
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;
    [Indexed]
    public string Kind { get; set; } = string.Empty;
    public string Key { get; set; } = string.Empty;
    public string Json { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }
    public bool IsDirty { get; set; }
}

[Table("FeatureUses")]
public sealed class FeatureUseRecord
{
    [PrimaryKey]
    public string Id { get; set; } = string.Empty;
    public string Feature { get; set; } = string.Empty;
    public string Day { get; set; } = string.Empty;
    public int Opened { get; set; }
    public int Finished { get; set; }
}

public sealed class SqliteLearnerStore(LocalDbContext database, IDateTimeProvider clock, IXpStreakCalculator days) : ILearnerStore
{
    private const string CursorKey = "learner-cursor", OwnerKey = "learner-owner";
    private static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);
    private readonly SemaphoreSlim _syncing = new(1, 1);

    private sealed record Cursor(DateTime? SinceUtc);

    private sealed record Owner(string Id);

    private static string IdOf(string kind, string key) => kind + "|" + key;

    public async Task<T?> GetAsync<T>(string kind, string key, CancellationToken ct = default) where T : class
    {
        var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
        var row = await connection.FindAsync<LearnerItemRecord>(IdOf(kind, key)).ConfigureAwait(false);
        return row is null or { IsDeleted: true } ? null : Read<T>(row);
    }

    public async Task<IReadOnlyList<LearnerEntry<T>>> ListAsync<T>(string kind, CancellationToken ct = default) where T : class
    {
        var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
        var rows = await connection.Table<LearnerItemRecord>().Where(r => r.Kind == kind && !r.IsDeleted).ToListAsync().ConfigureAwait(false);
        return rows.OrderBy(r => r.Key, StringComparer.Ordinal).Select(r => (r, Value: Read<T>(r))).Where(p => p.Value is not null)
            .Select(p => new LearnerEntry<T>(p.r.Key, p.Value!, Utc(p.r.UpdatedAt))).ToList();
    }

    public Task SaveAsync<T>(string kind, string key, T value, CancellationToken ct = default) where T : class =>
        SaveManyAsync(kind, [new KeyValuePair<string, T>(key, value)], ct);

    public async Task SaveManyAsync<T>(string kind, IEnumerable<KeyValuePair<string, T>> values, CancellationToken ct = default) where T : class
    {
        var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
        var now = clock.UtcNow;
        var rows = values.Select(v => new LearnerItemRecord
        {
            Id = IdOf(kind, v.Key), Kind = kind, Key = v.Key, Json = JsonSerializer.Serialize(v.Value, Options), UpdatedAt = now, IsDirty = kind != LearnerKinds.Device
        }).ToList();
        await connection.RunInTransactionAsync(c =>
        {
            foreach (var row in rows) c.InsertOrReplace(row);
        }).ConfigureAwait(false);
    }

    public async Task RemoveAsync(string kind, string key, CancellationToken ct = default)
    {
        var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
        if (kind == LearnerKinds.Device)
        {
            await connection.DeleteAsync<LearnerItemRecord>(IdOf(kind, key)).ConfigureAwait(false);
            return;
        }

        await connection.InsertOrReplaceAsync(new LearnerItemRecord
        {
            Id = IdOf(kind, key), Kind = kind, Key = key, UpdatedAt = clock.UtcNow, IsDeleted = true, IsDirty = true
        }).ConfigureAwait(false);
    }

    public async Task CountAsync(string feature, bool finished = false, CancellationToken ct = default)
    {
        var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
        string day = days.ResolveLocalDate(clock.UtcNow, "Asia/Ho_Chi_Minh").ToString("yyyy-MM-dd");
        string id = feature + "|" + day;
        await connection.RunInTransactionAsync(c =>
        {
            var row = c.Find<FeatureUseRecord>(id) ?? new FeatureUseRecord { Id = id, Feature = feature, Day = day };
            if (finished) row.Finished++;
            else row.Opened++;
            c.InsertOrReplace(row);
        }).ConfigureAwait(false);
    }

    public async Task SyncAsync(string owner, Func<LearnerSyncRequest, CancellationToken, Task<LearnerSyncResponse?>> send, bool fromStart, CancellationToken ct = default)
    {
        await _syncing.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var connection = await database.GetConnectionAsync(ct).ConfigureAwait(false);
            fromStart |= await ChangeOwnerAsync(connection, owner, ct).ConfigureAwait(false);
            if (fromStart) await connection.ExecuteAsync("UPDATE LearnerItems SET IsDirty = 1 WHERE Kind <> ? AND Kind NOT LIKE '~%'", LearnerKinds.Device).ConfigureAwait(false);
            var since = fromStart ? null : (await GetAsync<Cursor>(LearnerKinds.Device, CursorKey, ct).ConfigureAwait(false))?.SinceUtc;

            while (true)
            {
                var dirty = await connection.QueryAsync<LearnerItemRecord>("SELECT * FROM LearnerItems WHERE IsDirty = 1 AND Kind NOT LIKE '~%' LIMIT ?", LearnerSyncRequest.MaxItems).ConfigureAwait(false);
                var uses = await connection.Table<FeatureUseRecord>().ToListAsync().ConfigureAwait(false);
                var answer = await send(new LearnerSyncRequest(since,
                    dirty.Select(r => new LearnerItemDto(r.Kind, r.Key, r.Json, Utc(r.UpdatedAt), r.IsDeleted)).ToList(),
                    uses.Select(u => new FeatureUseDto(u.Feature, DateOnly.Parse(u.Day, System.Globalization.CultureInfo.InvariantCulture), u.Opened, u.Finished)).ToList()), ct).ConfigureAwait(false);
                if (answer is null) return;

                await connection.RunInTransactionAsync(c =>
                {
                    // Vừa gửi xong mà người học sửa tiếp thì mục đó vẫn còn phải gửi
                    foreach (var sent in dirty) c.Execute("UPDATE LearnerItems SET IsDirty = 0 WHERE Id = ? AND UpdatedAt = ?", sent.Id, sent.UpdatedAt);
                    foreach (var use in uses) c.Execute("UPDATE FeatureUses SET Opened = Opened - ?, Finished = Finished - ? WHERE Id = ?", use.Opened, use.Finished, use.Id);
                    c.Execute("DELETE FROM FeatureUses WHERE Opened <= 0 AND Finished <= 0");
                    foreach (var item in answer.Items)
                    {
                        string id = IdOf(item.Kind, item.Key);
                        var mine = c.Find<LearnerItemRecord>(id);
                        if (mine is { IsDirty: true } && Utc(mine.UpdatedAt) > item.UpdatedAt.ToUniversalTime()) continue;
                        c.InsertOrReplace(new LearnerItemRecord
                        {
                            Id = id, Kind = item.Kind, Key = item.Key, Json = item.Json, UpdatedAt = item.UpdatedAt.ToUniversalTime(), IsDeleted = item.IsDeleted
                        });
                    }
                }).ConfigureAwait(false);
                since = answer.ServerTimeUtc;
                await SaveAsync(LearnerKinds.Device, CursorKey, new Cursor(since), ct).ConfigureAwait(false);
                if (dirty.Count < LearnerSyncRequest.MaxItems) return;
            }
        }
        finally
        {
            _syncing.Release();
        }
    }

    /// <summary>Máy dùng chung: dữ liệu của tài khoản trước nằm yên dưới tên riêng, người đó đăng nhập lại thì trả về đúng chỗ.</summary>
    private async Task<bool> ChangeOwnerAsync(SQLiteAsyncConnection connection, string owner, CancellationToken ct)
    {
        string? before = (await GetAsync<Owner>(LearnerKinds.Device, OwnerKey, ct).ConfigureAwait(false))?.Id;
        if (before == owner) return false;
        await connection.RunInTransactionAsync(c =>
        {
            string mine = $"~{owner}~";
            if (before is not null)
            {
                string theirs = $"~{before}~";
                c.Execute("UPDATE LearnerItems SET Id = ? || Id, Kind = ? || Kind WHERE (Kind <> ? OR Id LIKE ?) AND Kind NOT LIKE '~%'", theirs, theirs, LearnerKinds.Device, "%" + LearnerKinds.VoicePrefix + "%");
                c.Execute("DELETE FROM FeatureUses");
            }

            c.Execute("UPDATE OR REPLACE LearnerItems SET Id = substr(Id, ?), Kind = substr(Kind, ?) WHERE Kind LIKE ?", mine.Length + 1, mine.Length + 1, mine + "%");
        }).ConfigureAwait(false);
        await SaveAsync(LearnerKinds.Device, OwnerKey, new Owner(owner), ct).ConfigureAwait(false);
        return true;
    }

    private static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);

    /// <summary>Bản app mới hơn trên máy khác có thể ghi dạng mà bản này chưa hiểu: bỏ qua mục đó, không làm hỏng cả trang.</summary>
    private static T? Read<T>(LearnerItemRecord row) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize<T>(row.Json, Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
