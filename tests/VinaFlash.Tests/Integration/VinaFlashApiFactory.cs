using VinaFlash.Infrastructure.Server.Persistence;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace VinaFlash.Tests.Integration;

/// <summary>
/// WebApplicationFactory chạy trên SQLite In-Memory thật (hỗ trợ khóa ngoại & unique index)
/// giúp integration test chạy cực nhanh và độc lập với Docker.
/// </summary>
public sealed class VinaFlashApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly SqliteConnection _connection = new("DataSource=:memory:");

    public async Task InitializeAsync()
    {
        await _connection.OpenAsync();
        using var scope = Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.EnsureCreatedAsync();
        await RoleSeeder.SeedRolesAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.SampleCourseSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.ShopSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.PracticeTagSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.AvatarSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.QuestAndMedalSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.SeasonalEventSeeder.SeedAsync(Services);
        await VinaFlash.Infrastructure.Server.Persistence.Seed.RichContentSeeder.SeedAsync(Services);
    }

    public new async Task DisposeAsync()
    {
        await _connection.CloseAsync();
        await _connection.DisposeAsync();
        await base.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = "Host=localhost;Database=unused",
                ["Jwt:Issuer"] = "VinaFlash.Test",
                ["Jwt:Audience"] = "VinaFlash.TestClients",
                ["Jwt:SecretKey"] = "IntegrationTest_SuperSecretKey_AtLeast32CharactersLong!",
                ["Jwt:AccessTokenMinutes"] = "15",
                ["Jwt:RefreshTokenDays"] = "14"
            });
        });

        builder.ConfigureServices(services =>
        {
            services.RemoveAll(typeof(DbContextOptions<AppDbContext>));
            services.RemoveAll(typeof(AppDbContext));

            services.AddDbContext<AppDbContext>(options =>
                options.UseSqlite(_connection));
        });
    }
}
