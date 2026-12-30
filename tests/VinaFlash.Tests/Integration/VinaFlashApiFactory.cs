using System.Data.Common;
using VinaFlash.Infrastructure.Server.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace VinaFlash.Tests.Integration;

/// <summary>
/// WebApplicationFactory chạy trên SQLite In-Memory thật (hỗ trợ khóa ngoại & unique index)
/// giúp integration test chạy cực nhanh và độc lập với Docker.
/// Đặt biến VINAFLASH_TEST_POSTGRES (chuỗi kết nối, không kèm Database) để chạy đúng bộ test này trên PostgreSQL thật:
/// mỗi factory tạo một database riêng, chạy đủ migration rồi xóa khi xong.
/// </summary>
public class VinaFlashApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    // File tạm thay vì :memory: để mỗi yêu cầu có kết nối riêng, nhờ đó test được các thao tác đồng thời
    private readonly string _sqlitePath = Path.Combine(Path.GetTempPath(), $"vf_test_{Guid.NewGuid():N}.db");
    private readonly SqliteConnection _connection;
    private readonly string? _postgres = Environment.GetEnvironmentVariable("VINAFLASH_TEST_POSTGRES") is { Length: > 0 } server
        ? $"{server.TrimEnd(';')};Database=vf_test_{Guid.NewGuid():N};Maximum Pool Size=10"
        : null;

    public const string JobSecret = "IntegrationTest_JobSecret_AtLeast32Characters";

    protected virtual string EnvironmentName => "Testing";

    public VinaFlashApiFactory() => _connection = new SqliteConnection($"Data Source={_sqlitePath}");

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        if (_postgres is not null)
        {
            // Ngoài môi trường Testing, API từ chối khởi động nếu database chưa migrate, nên phải migrate trước khi dựng host
            await using var migrator = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseNpgsql(_postgres).Options);
            await migrator.Database.MigrateAsync();
        }

        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (_postgres is null)
        {
            await db.Database.EnsureCreatedAsync();
            // WAL cho phép đọc/ghi đồng thời không chặn nhau khi nhiều yêu cầu chạy song song trong test
            await db.Database.ExecuteSqlRawAsync("PRAGMA journal_mode=WAL;");
        }
        await RoleSeeder.SeedRolesAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.SampleCourseSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.ShopSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.TopUpSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.PracticeTagSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.AvatarSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.QuestAndMedalSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.SeasonalEventSeeder.SeedAsync(Services);
        // Ngày sự kiện là ngày thật cố định; test phải chạy được quanh năm nên dời Giáng sinh về hiện tại
        var xmas = await db.SeasonalEvents.SingleAsync(e => e.Code == "xmas_winter_2026");
        (xmas.StartsAtUtc, xmas.EndsAtUtc) = (DateTime.UtcNow.AddDays(-5), DateTime.UtcNow.AddDays(25));
        await db.SaveChangesAsync();
        await VinaFlash.Infrastructure.Server.Persistence.Seed.RichContentSeeder.SeedAsync(Services);
    }

    public new async Task DisposeAsync()
    {
        if (_postgres is not null)
        {
            using var scope = Services.CreateScope();
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }

        await _connection.CloseAsync();
        await _connection.DisposeAsync();
        await base.DisposeAsync();
        SqliteConnection.ClearAllPools();
        foreach (string suffix in new[] { "", "-wal", "-shm", "-journal" })
        {
            try
            {
                File.Delete(_sqlitePath + suffix);
            }
            catch (IOException)
            {
                // Hệ điều hành còn giữ file thì để thư mục tạm tự dọn
            }
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused",
                ["Jwt:Issuer"] = "VinaFlash.Test",
                ["Jwt:Audience"] = "VinaFlash.TestClients",
                ["Jwt:SecretKey"] = "IntegrationTest_SuperSecretKey_AtLeast32CharactersLong!",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "14",
                ["Jobs:Secret"] = JobSecret
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<AppDbContext>));
            services.RemoveAll(typeof(AppDbContext));
            // Từ EF Core 9, cấu hình UseNpgsql được đăng ký riêng, phải gỡ thì mới thay được bằng SQLite
            services.RemoveAll<IDbContextOptionsConfiguration<AppDbContext>>();

            services.AddDbContext<AppDbContext>(options =>
            {
                if (_postgres is null)
                {
                    options.UseSqlite(_connection.ConnectionString)
                        .AddInterceptors(SqliteBusyTimeoutInterceptor.Instance);
                }
                else
                {
                    options.UseNpgsql(_postgres, npgsql => npgsql.EnableRetryOnFailure());
                }
            });
        });
    }

    /// <summary>
    /// Đặt PRAGMA busy_timeout ở tầng SQLite gốc cho mọi kết nối mở ra: Default Timeout của Microsoft.Data.Sqlite
    /// không bọc hết bước xả reader (SqliteDataRecord.Dispose / NextResult), nên hai kết nối ghi cùng lúc dễ dính Error 5.
    /// </summary>
    private sealed class SqliteBusyTimeoutInterceptor : DbConnectionInterceptor
    {
        public static readonly SqliteBusyTimeoutInterceptor Instance = new();

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA busy_timeout = 30000;";
            cmd.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await using var cmd = connection.CreateCommand();
            cmd.CommandText = "PRAGMA busy_timeout = 30000;";
            await cmd.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
