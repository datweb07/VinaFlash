using EnglishFlash.Application.Interfaces;
using EnglishFlash.Application.Services;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Infrastructure.Local.Repositories;
using EnglishFlash.Infrastructure.Local.Services;
using Microsoft.Extensions.DependencyInjection;

namespace EnglishFlash.Infrastructure.Local;

public static class DependencyInjection
{
    /// <summary>
    /// Đăng ký toàn bộ dịch vụ Application và SQLite Local Infrastructure cho app Mobile (hoặc test).
    /// </summary>
    public static IServiceCollection AddLocalInfrastructure(
        this IServiceCollection services,
        string databasePath)
    {
        services.AddSingleton(new LocalDatabaseOptions(databasePath));
        services.AddSingleton<LocalDbContext>();

        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<ISm2Scheduler, Sm2Scheduler>();
        services.AddSingleton<IReviewQueueService, ReviewQueueService>();

        services.AddSingleton<IDeckRepository, SqliteDeckRepository>();
        services.AddSingleton<ICardRepository, SqliteCardRepository>();
        services.AddSingleton<IReviewLogRepository, SqliteReviewLogRepository>();
        services.AddSingleton<ILocalDatabaseSeeder, LocalDatabaseSeeder>();

        services.AddSingleton<IApiClient, EnglishFlashApiClient>();
        services.AddSingleton<ISyncService, LocalSyncService>();

        return services;
    }
}
