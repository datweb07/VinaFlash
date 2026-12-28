using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Rewards;
using VinaFlash.Application.Services;
using VinaFlash.Application.Speaking;
using VinaFlash.Infrastructure.Local.Persistence;
using VinaFlash.Infrastructure.Local.Repositories;
using VinaFlash.Infrastructure.Local.Services;
using Microsoft.Extensions.DependencyInjection;

namespace VinaFlash.Infrastructure.Local;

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
        services.AddSingleton<VinaFlash.Application.Exercises.IAnswerGradingService, VinaFlash.Application.Exercises.AnswerGradingService>();
        services.AddSingleton<IPronunciationAssessor, LocalPronunciationAssessor>();
        services.AddSingleton<IXpStreakCalculator, XpStreakCalculator>();

        services.AddSingleton<IDeckRepository, SqliteDeckRepository>();
        services.AddSingleton<ICardRepository, SqliteCardRepository>();
        services.AddSingleton<IReviewLogRepository, SqliteReviewLogRepository>();
        services.AddSingleton<ILocalLearningRepository, SqliteLearningRepository>();
        services.AddSingleton<ILocalWalletRepository, SqliteLocalWalletRepository>();
        services.AddSingleton<IRewardPersistenceStore, SqliteRewardPersistenceStore>();
        services.AddSingleton<IRewardQueue, RewardQueueService>();
        services.AddSingleton<VinaFlash.Application.Learner.ILearnerStore, SqliteLearnerStore>();
        services.AddSingleton<VinaFlash.Application.Learner.WordBank>();
        services.AddSingleton<VinaFlash.Application.Learner.Teach.TeachService>();
        services.AddSingleton<VinaFlash.Application.Learner.Stories.StoryService>();
        services.AddSingleton<VinaFlash.Application.Learner.Events.EventService>();
        services.AddSingleton<VinaFlash.Application.Learner.CanDo.CanDoService>();
        services.AddSingleton<VinaFlash.Application.Learner.Capture.CaptureService>();
        services.AddSingleton<VinaFlash.Application.Learner.First.FirstMinuteService>();
        services.AddSingleton<VinaFlash.Application.Learner.Comeback.ComebackService>();
        services.AddSingleton<VinaFlash.Application.Learner.IWordLookup, Dictionary.BundledDictionary>();
        services.AddSingleton<ILocalDatabaseSeeder, LocalDatabaseSeeder>();

        services.AddSingleton<IApiClient, VinaFlashApiClient>();
        services.AddSingleton<ISyncService, LocalSyncService>();
        services.AddSingleton<VinaFlash.Application.Energy.IEnergyClient, LocalEnergyService>();

        return services;
    }
}
