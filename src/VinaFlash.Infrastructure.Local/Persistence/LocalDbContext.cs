using VinaFlash.Infrastructure.Local.Persistence.Models;
using SQLite;
using VinaFlash.Application.Learner;

namespace VinaFlash.Infrastructure.Local.Persistence;

/// <summary>
/// Quản lý kết nối SQLite bất đồng bộ và đảm bảo các bảng được khởi tạo đúng 1 lần (thread-safe).
/// </summary>
public sealed class LocalDbContext : IAsyncDisposable
{
    private const SQLiteOpenFlags Flags =
        SQLiteOpenFlags.ReadWrite |
        SQLiteOpenFlags.Create |
        SQLiteOpenFlags.SharedCache;

    private readonly string _databasePath;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private SQLiteAsyncConnection? _connection;
    private bool _initialized;

    public LocalDbContext(LocalDatabaseOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        if (string.IsNullOrWhiteSpace(options.DatabasePath))
        {
            throw new ArgumentException("DatabasePath cannot be empty.", nameof(options));
        }

        _databasePath = options.DatabasePath;
    }

    public async Task<SQLiteAsyncConnection> GetConnectionAsync(CancellationToken ct = default)
    {
        if (_initialized && _connection is not null)
        {
            return _connection;
        }

        await _initLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!_initialized)
            {
                var directory = Path.GetDirectoryName(_databasePath);
                if (!string.IsNullOrWhiteSpace(directory))
                {
                    Directory.CreateDirectory(directory);
                }

                // Khởi tạo native SQLite provider (bắt buộc trên một số nền tảng Android/Windows)
                SQLitePCL.Batteries_V2.Init();

                _connection = await OpenAsync().ConfigureAwait(false);

                await MoveFakeAttemptsAsync(_connection).ConfigureAwait(false);

                _initialized = true;
            }

            return _connection!;
        }
        finally
        {
            _initLock.Release();
        }
    }

    private async Task<SQLiteAsyncConnection> OpenAsync()
    {
        var connection = new SQLiteAsyncConnection(_databasePath, Flags, storeDateTimeAsTicks: true);
        try
        {
            await CreateTablesAsync(connection).ConfigureAwait(false);
            return connection;
        }
        catch (SQLiteException ex)
        {
            await connection.CloseAsync().ConfigureAwait(false);
            if (ex.Result is not (SQLite3.Result.NonDBFile or SQLite3.Result.Corrupt)) throw;
        }

        // Tệp hỏng (mất điện, ổ đĩa lỗi): để nguyên tệp cũ sang bên cạnh rồi mở tệp mới. Người có tài khoản tải lại được từ máy chủ
        string aside = $"{_databasePath}.hong-{DateTime.UtcNow:yyyyMMddHHmmss}";
        foreach (string tail in new[] { "", "-wal", "-shm", "-journal" })
        {
            if (File.Exists(_databasePath + tail)) File.Move(_databasePath + tail, aside + tail, overwrite: true);
        }

        connection = new SQLiteAsyncConnection(_databasePath, Flags, storeDateTimeAsTicks: true);
        await CreateTablesAsync(connection).ConfigureAwait(false);
        await connection.InsertOrReplaceAsync(new DeviceOwnerRecord { UserId = Rebuilt }).ConfigureAwait(false);
        return connection;
    }

    // Dấu "tệp vừa dựng lại": lần đồng bộ tới phải tải đủ từ đầu chứ không chỉ phần mới
    private static readonly Guid Rebuilt = Guid.Empty;

    private static async Task CreateTablesAsync(SQLiteAsyncConnection connection)
    {
        await connection.CreateTableAsync<DeckRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<CardRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<ReviewLogRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<CourseRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<UnitRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<LessonRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<ExerciseRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<LessonAttemptRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<PlacementSkipRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<UserProfileStatsRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<PendingRewardRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<Services.HomeCacheRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<LocalWalletCacheRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<Services.EnergyStateRecord>().ConfigureAwait(false);

        await connection.CreateTableAsync<Repositories.LearnerItemRecord>().ConfigureAwait(false);
        await connection.CreateTableAsync<Repositories.FeatureUseRecord>().ConfigureAwait(false);

        await connection.CreateTableAsync<DeviceOwnerRecord>().ConfigureAwait(false);
    }

    // Những bảng thuộc về một người học, không phải nội dung khóa học
    private static readonly string[] PersonalTables =
        ["decks", "cards", "review_logs", "LessonAttempts", "PlacementSkips", "UserProfileStats", "PendingRewards", "LearnerItems", "FeatureUses"];

    // Bản sao số liệu của máy chủ: tải lại được nên chỉ xóa, không cất
    private static readonly string[] CacheTables = ["HomeCacheRecord", "LocalWalletCache", "EnergyState"];

    /// <summary>
    /// Ghi nhận dữ liệu trên máy là của tài khoản này. Dữ liệu của khách thì nhập vào tài khoản. Dữ liệu của một tài khoản khác thì
    /// cất nguyên vào tệp riêng (kể cả phần chưa đồng bộ), lấy lại khi người đó đăng nhập; nếu không, thẻ và lượt học của người này
    /// sẽ hiện ra và được gửi lên tài khoản của người kia.
    /// </summary>
    /// <returns>true nếu máy vừa đổi sang người khác hoặc tệp dữ liệu vừa dựng lại, cần tải lại toàn bộ từ máy chủ.</returns>
    public async Task<bool> ClaimAsync(Guid userId, CancellationToken ct = default)
    {
        var conn = await GetConnectionAsync(ct).ConfigureAwait(false);
        await _ownerLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var owner = await conn.FindAsync<DeviceOwnerRecord>(1).ConfigureAwait(false);
            if (owner?.UserId == userId) return false;
            if (owner is null || owner.UserId == Rebuilt)
            {
                await conn.InsertOrReplaceAsync(new DeviceOwnerRecord { UserId = userId }).ConfigureAwait(false);
                return owner is not null;
            }

            string mine = KeepPath(userId), theirs = KeepPath(owner.UserId);
            Directory.CreateDirectory(Path.GetDirectoryName(theirs)!);
            // Ghi ra tệp nháp rồi mới đổi tên: tắt máy giữa chừng thì lần sau làm lại từ đầu, dữ liệu gốc còn nguyên
            string draft = theirs + ".new";
            File.Delete(draft);
            await conn.ExecuteAsync("ATTACH DATABASE ? AS keep", draft).ConfigureAwait(false);
            try
            {
                foreach (string table in PersonalTables)
                    await conn.ExecuteAsync($"CREATE TABLE keep.\"{table}\" AS SELECT * FROM main.\"{table}\"").ConfigureAwait(false);
            }
            finally
            {
                await conn.ExecuteAsync("DETACH DATABASE keep").ConfigureAwait(false);
            }

            File.Move(draft, theirs, overwrite: true);

            bool returning = File.Exists(mine);
            if (returning) await conn.ExecuteAsync("ATTACH DATABASE ? AS keep", mine).ConfigureAwait(false);
            try
            {
                await conn.RunInTransactionAsync(db =>
                {
                    foreach (string table in PersonalTables.Concat(CacheTables)) db.Execute($"DELETE FROM main.\"{table}\"");
                    if (returning) foreach (string table in PersonalTables) Restore(db, table);
                    db.InsertOrReplace(new DeviceOwnerRecord { UserId = userId });
                }).ConfigureAwait(false);
            }
            finally
            {
                if (returning) await conn.ExecuteAsync("DETACH DATABASE keep").ConfigureAwait(false);
            }

            return true;
        }
        finally
        {
            _ownerLock.Release();
        }
    }

    /// <summary>
    /// Xóa hẳn dữ liệu của một tài khoản khỏi máy: phần đang dùng nếu máy đang giữ dữ liệu của người đó, và tệp đã cất riêng.
    /// Nội dung khóa học không thuộc về ai nên để nguyên.
    /// </summary>
    /// <returns>Các dòng riêng của máy (<c>device</c>) vừa xóa, để nơi gọi xóa nốt những tệp mà chúng trỏ tới.</returns>
    public async Task<IReadOnlyList<Repositories.LearnerItemRecord>> ForgetAsync(Guid userId, CancellationToken ct = default)
    {
        const string onDevice = "SELECT * FROM \"LearnerItems\" WHERE Kind = ?";
        var conn = await GetConnectionAsync(ct).ConfigureAwait(false);
        await _ownerLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            var gone = new List<Repositories.LearnerItemRecord>();
            string kept = KeepPath(userId);
            if (File.Exists(kept))
            {
                var old = new SQLiteAsyncConnection(kept);
                gone.AddRange(await old.QueryAsync<Repositories.LearnerItemRecord>(onDevice, LearnerKinds.Device).ConfigureAwait(false));
                await old.CloseAsync().ConfigureAwait(false);
                File.Delete(kept);
            }

            if ((await conn.FindAsync<DeviceOwnerRecord>(1).ConfigureAwait(false))?.UserId != userId) return gone;
            gone.AddRange(await conn.QueryAsync<Repositories.LearnerItemRecord>(onDevice, LearnerKinds.Device).ConfigureAwait(false));
            await conn.RunInTransactionAsync(db =>
            {
                foreach (string table in PersonalTables.Concat(CacheTables)) db.Execute($"DELETE FROM main.\"{table}\"");
                db.DeleteAll<DeviceOwnerRecord>();
            }).ConfigureAwait(false);
            // SQLite chỉ đánh dấu chỗ trống, chữ cũ vẫn đọc được trong tệp cho tới khi ghi đè
            await conn.ExecuteAsync("VACUUM").ConfigureAwait(false);
            return gone;
        }
        finally
        {
            _ownerLock.Release();
        }
    }

    // Tệp cất từ bản app cũ có thể thiếu cột mới, nên chỉ chép những cột cả hai bên cùng có
    private static void Restore(SQLiteConnection db, string table)
    {
        var kept = Columns("keep");
        string columns = string.Join(", ", Columns("main").Where(kept.Contains).Select(c => $"\"{c}\""));
        if (columns.Length > 0) db.Execute($"INSERT OR REPLACE INTO main.\"{table}\" ({columns}) SELECT {columns} FROM keep.\"{table}\"");

        HashSet<string> Columns(string schema) =>
            [.. db.QueryScalars<string>($"SELECT name FROM pragma_table_info('{table}', '{schema}')")];
    }

    private string KeepPath(Guid userId) => Path.Combine(Path.GetDirectoryName(Path.GetFullPath(_databasePath))!, "accounts", $"{userId:N}.db3");

    private readonly SemaphoreSlim _ownerLock = new(1, 1);

    /// <summary>
    /// Bản cũ (và máy chủ bản cũ) ghi bài được bỏ qua nhờ kiểm tra đầu vào thành lượt học giả. Chuyển chúng sang bảng riêng.
    /// Lượt học thật chỉ có 0 XP khi cùng ngày đã có lượt được XP ở bài đó, nên không bị nhận nhầm.
    /// </summary>
    internal static async Task MoveFakeAttemptsAsync(SQLiteAsyncConnection connection)
    {
        const string Fake = """
            IsPassed = 1 AND XpAwarded = 0 AND DurationSeconds = 30 AND IsSynced = 1
            AND COALESCE(SpokenCount, 0) = 0 AND CompletedAt = CreatedAt
            AND NOT EXISTS (SELECT 1 FROM LessonAttempts r WHERE r.LessonId = LessonAttempts.LessonId
                            AND r.XpAwarded > 0 AND ABS(r.CompletedAt - LessonAttempts.CompletedAt) < 864000000000)
            """;
        await connection.ExecuteAsync($"INSERT OR IGNORE INTO PlacementSkips (LessonId) SELECT DISTINCT LessonId FROM LessonAttempts WHERE {Fake}").ConfigureAwait(false);
        await connection.ExecuteAsync($"DELETE FROM LessonAttempts WHERE {Fake} AND LessonId IN (SELECT LessonId FROM PlacementSkips)").ConfigureAwait(false);
    }

    public async ValueTask DisposeAsync()
    {
        if (_connection is not null)
        {
            await _connection.CloseAsync().ConfigureAwait(false);
            _connection = null;
        }

        _initLock.Dispose();
    }
}
