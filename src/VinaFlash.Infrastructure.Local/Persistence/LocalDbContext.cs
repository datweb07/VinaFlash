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
                await _connection.CreateTableAsync<UserProfileStatsRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<PendingRewardRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<Services.HomeCacheRecord>().ConfigureAwait(false);
                await _connection.CreateTableAsync<LocalWalletCacheRecord>().ConfigureAwait(false);

                _initialized = true;
            }

            return _connection!;
        }
        finally
        {
            _initLock.Release();
        }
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
