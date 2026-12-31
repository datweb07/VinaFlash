using System.Text;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Personalization;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Quests;
using VinaFlash.Application.RichContent;
using VinaFlash.Application.Services;
using VinaFlash.Application.Social;
using VinaFlash.Application.Speaking;
using VinaFlash.Infrastructure.Server.Identity;
using VinaFlash.Infrastructure.Server.Jobs;
using VinaFlash.Infrastructure.Server.Persistence;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace VinaFlash.Infrastructure.Server;

public static class DependencyInjection
{
    public static IServiceCollection AddServerInfrastructure(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        // 1. EF Core + PostgreSQL
        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection chưa được cấu hình.");

        services.AddDbContext<AppDbContext>(options =>
            options.UseNpgsql(connectionString, npgsql =>
                // Neon ngủ sau vài phút không dùng nên kết nối đầu tiên có thể đứt. Transaction viết tay phải bọc trong
                // Database.CreateExecutionStrategy(), nếu không EF sẽ báo lỗi.
                npgsql.EnableRetryOnFailure(maxRetryCount: 4, maxRetryDelay: TimeSpan.FromSeconds(5), errorCodesToAdd: null)));

        // 2. ASP.NET Core Identity
        services.AddIdentityCore<AppUser>(options =>
            {
                options.Password.RequiredLength = 8;
                options.Password.RequireDigit = true;
                options.Password.RequireUppercase = true;
                options.Password.RequireLowercase = true;
                options.Password.RequireNonAlphanumeric = false;
                options.User.RequireUniqueEmail = true;
            })
            .AddRoles<IdentityRole<Guid>>()
            .AddEntityFrameworkStores<AppDbContext>()
            .AddDefaultTokenProviders();

        // 3. JWT Bearer Authentication (cấu hình lazy qua IOptions<JwtOptions> để nhận đủ User Secrets / Env / Test config)
        services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.SectionName));

        services.AddAuthentication(options =>
            {
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer();

        services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<IOptions<JwtOptions>>((jwtBearerOptions, jwtOptionsAccessor) =>
            {
                var jwtOptions = jwtOptionsAccessor.Value;
                if (string.IsNullOrWhiteSpace(jwtOptions.SecretKey))
                {
                    return;
                }

                var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.SecretKey));
                jwtBearerOptions.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidateAudience = true,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    ValidIssuer = jwtOptions.Issuer,
                    ValidAudience = jwtOptions.Audience,
                    IssuerSigningKey = signingKey,
                    ClockSkew = TimeSpan.FromSeconds(30)
                };
                jwtBearerOptions.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var idClaim = context.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                        var status = context.HttpContext.RequestServices.GetRequiredService<IAccountStatusService>();
                        if (!Guid.TryParse(idClaim, out var userId) ||
                            !await status.CanUseAccountAsync(userId, context.HttpContext.RequestAborted))
                        {
                            context.Fail("Tài khoản đã bị khóa hoặc không còn tồn tại.");
                        }
                        else if (context.Principal!.IsInRole(VinaFlash.Application.Common.AppRoles.Admin) &&
                            !await status.IsAdminAsync(userId, context.HttpContext.RequestAborted))
                        {
                            context.Fail("Tài khoản không còn quyền quản trị.");
                        }
                    }
                };
            });

        services.AddAuthorization();

        // 4. Shared Application & Auth Services
        services.AddSingleton<IDateTimeProvider, SystemDateTimeProvider>();
        services.AddSingleton<ISm2Scheduler, Sm2Scheduler>();
        services.AddSingleton<IReviewQueueService, ReviewQueueService>();
        services.AddSingleton<VinaFlash.Application.Exercises.IAnswerGradingService, VinaFlash.Application.Exercises.AnswerGradingService>();
        services.AddSingleton<IPronunciationAssessor, LocalPronunciationAssessor>();
        services.AddSingleton<IXpStreakCalculator, XpStreakCalculator>();
        services.AddMemoryCache();
        services.AddScoped<VinaFlash.Infrastructure.Server.Features.SettingsSnapshot>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Features.IFeatureService, VinaFlash.Infrastructure.Server.Features.FeatureService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Features.IFeatureAdminService, VinaFlash.Infrastructure.Server.Features.FeatureAdminService>();
        services.AddHttpClient();
        services.AddScoped<VinaFlash.Infrastructure.Server.Releases.IReleaseService, VinaFlash.Infrastructure.Server.Releases.ReleaseService>();
        services.AddScoped<IAccountStatusService, AccountStatusService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.UserRestrictionService>();
        services.AddScoped<JwtTokenGenerator>();
        services.AddScoped<AuthService>();
        services.AddScoped<IAuthService>(s => s.GetRequiredService<AuthService>());
        services.Configure<GoogleSignInOptions>(configuration.GetSection(GoogleSignInOptions.SectionName));
        services.AddHttpClient<IGoogleSignInService, GoogleSignInService>(c => c.Timeout = TimeSpan.FromSeconds(15));
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.ILessonProgressService, VinaFlash.Infrastructure.Server.Services.LessonProgressService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.IStreakService, VinaFlash.Infrastructure.Server.Services.StreakService>();
        services.AddScoped<IEconomyService, VinaFlash.Infrastructure.Server.Services.EconomyService>();
        services.AddScoped<VinaFlash.Application.Plans.IEntitlementService, VinaFlash.Infrastructure.Server.Services.EntitlementService>();
        services.AddScoped<VinaFlash.Application.Plans.IPlanService, VinaFlash.Infrastructure.Server.Services.PlanService>();
        services.AddScoped<VinaFlash.Application.Energy.IEnergyService, VinaFlash.Infrastructure.Server.Services.EnergyService>();
        services.AddScoped<IPracticeService, VinaFlash.Infrastructure.Server.Services.PracticeService>();
        services.AddScoped<IAvatarProfileService, VinaFlash.Infrastructure.Server.Services.AvatarProfileService>();
        services.AddScoped<IAchievementAndQuestService, VinaFlash.Infrastructure.Server.Services.AchievementAndQuestService>();
        services.AddScoped<ISocialService, VinaFlash.Infrastructure.Server.Services.SocialService>();
        services.AddScoped<IFeedService, VinaFlash.Infrastructure.Server.Services.FeedService>();
        services.AddScoped<IFriendEngagementService, VinaFlash.Infrastructure.Server.Services.FriendEngagementService>();
        services.AddScoped<ISeasonalEventService, VinaFlash.Infrastructure.Server.Services.SeasonalEventService>();
        services.AddScoped<ILeagueService, VinaFlash.Infrastructure.Server.Services.LeagueService>();
        services.AddScoped<IPersonalizationService, VinaFlash.Infrastructure.Server.Services.PersonalizationService>();
        services.AddScoped<IRichContentService, VinaFlash.Infrastructure.Server.Services.RichContentService>();
        services.AddScoped<IPushNotificationSender, VinaFlash.Infrastructure.Server.Services.FcmHttpPushNotificationSender>();
        services.AddScoped<INotificationService, VinaFlash.Infrastructure.Server.Services.NotificationService>();
        services.Configure<VinaFlash.Infrastructure.Server.Services.AiTutorOptions>(
            configuration.GetSection(VinaFlash.Infrastructure.Server.Services.AiTutorOptions.SectionName));
        services.AddSingleton<VinaFlash.Infrastructure.Server.Services.AiModelBudget>();
        services.AddSingleton<VinaFlash.Infrastructure.Server.Services.AiTurnGate>();
        // Giữ đường truyền tới AI mở lâu: bắt tay lại mỗi lượt mất thêm vài trăm mili giây
        services.AddHttpClient<IAiTutor, VinaFlash.Infrastructure.Server.Services.HttpAiTutorProvider>()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(15), PooledConnectionIdleTimeout = TimeSpan.FromMinutes(10), ConnectTimeout = TimeSpan.FromSeconds(5) })
            .SetHandlerLifetime(Timeout.InfiniteTimeSpan);
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.AiReportService>();
        services.AddScoped<IAiTutorService, VinaFlash.Infrastructure.Server.Services.AiTutorService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.IAgeGuard, VinaFlash.Infrastructure.Server.Services.AgeGuard>();
        services.AddSingleton<VinaFlash.Application.Interfaces.IEmailSender, VinaFlash.Infrastructure.Server.Services.BrevoEmailSender>();
        services.AddScoped<VinaFlash.Application.Interfaces.IPasswordService, VinaFlash.Infrastructure.Server.Identity.PasswordService>();
        services.AddSingleton<VinaFlash.Infrastructure.Server.Services.FcmAccessTokenProvider>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.ICampaignSender, VinaFlash.Infrastructure.Server.Services.CampaignSender>();
        services.Configure<VinaFlash.Infrastructure.Server.Payments.PaymentOptions>(
            configuration.GetSection(VinaFlash.Infrastructure.Server.Payments.PaymentOptions.SectionName));
        services.PostConfigure<VinaFlash.Infrastructure.Server.Payments.PaymentOptions>(o =>
            configuration.GetSection(VinaFlash.Infrastructure.Server.Payments.SepayOptions.SectionName).Bind(o.Sepay));
        services.AddHttpClient<VinaFlash.Infrastructure.Server.Payments.ISepayClient, VinaFlash.Infrastructure.Server.Payments.SepayClient>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Payments.IPaymentService, VinaFlash.Infrastructure.Server.Payments.PaymentService>();
        services.AddScoped<IScheduledJob, VinaFlash.Infrastructure.Server.Payments.PaymentReconcileJob>();
        services.AddScoped<IScheduledJob, RemindersJob>();
        services.AddScoped<IScheduledJob, LeagueSettleJob>();
        services.AddScoped<IScheduledJob, DailyMaintenanceJob>();
        services.AddScoped<IJobRunner, JobRunner>();
        services.AddScoped<IComplianceService, VinaFlash.Infrastructure.Server.Services.ComplianceService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.ILearnerSyncService, VinaFlash.Infrastructure.Server.Services.LearnerSyncService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Services.IAuditLogService, VinaFlash.Infrastructure.Server.Services.AuditLogService>();
        services.Configure<VinaFlash.Infrastructure.Server.Storage.R2StorageOptions>(
            configuration.GetSection(VinaFlash.Infrastructure.Server.Storage.R2StorageOptions.SectionName));
        services.Configure<VinaFlash.Infrastructure.Server.Storage.CloudinaryOptions>(
            configuration.GetSection(VinaFlash.Infrastructure.Server.Storage.CloudinaryOptions.SectionName));
        services.AddSingleton<VinaFlash.Infrastructure.Server.Storage.MediaStorageService>();
        services.AddHttpClient<VinaFlash.Infrastructure.Server.Storage.CloudinaryStorageService>();
        services.AddScoped<VinaFlash.Infrastructure.Server.Storage.IMediaStorageService>(sp =>
            VinaFlash.Infrastructure.Server.Storage.MediaProvider.UsesCloudinary(configuration)
                ? sp.GetRequiredService<VinaFlash.Infrastructure.Server.Storage.CloudinaryStorageService>()
                : sp.GetRequiredService<VinaFlash.Infrastructure.Server.Storage.MediaStorageService>());
        services.AddHttpClient<VinaFlash.Infrastructure.Server.Services.IHumanCheck, VinaFlash.Infrastructure.Server.Services.TurnstileHumanCheck>();
        services.AddHttpClient<VinaFlash.Infrastructure.Server.Services.IServiceHealth, VinaFlash.Infrastructure.Server.Services.ServiceHealth>(c => c.Timeout = TimeSpan.FromSeconds(15));

        return services;
    }
}
