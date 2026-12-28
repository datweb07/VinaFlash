using VinaFlash.Infrastructure.Local.Persistence.Models;
using SQLite;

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

                _connection = new SQLiteAsyncConnection(_databasePath, Flags, storeDateTimeAsTicks: true);
                await _connection.CreateTableAsync<DeckRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<CardRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<ReviewLogRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<CourseRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<UnitRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<LessonRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<ExerciseRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<LessonAttemptRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<PlacementSkipRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<UserProfileStatsRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<PendingRewardRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<Services.HomeCacheRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<LocalWalletCacheRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<Services.EnergyStateRecord>().ConfigureAwait(false);

                await _connection.CreateTableAsync<Repositories.LearnerItemRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<Repositories.FeatureUseRecord>().ConfigureAwait(false);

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
