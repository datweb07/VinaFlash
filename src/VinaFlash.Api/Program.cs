using System.Threading.RateLimiting;
using FluentValidation;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;
using Serilog;
using VinaFlash.Api.Middleware;
using VinaFlash.Application.Validators;
using VinaFlash.Infrastructure.Server;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Persistence.Seed;

var builder = WebApplication.CreateBuilder(args);

// 0. Cấu hình Serilog structured logging
builder.Host.UseSerilog((context, loggerConfig) =>
{
    loggerConfig
        .ReadFrom.Configuration(context.Configuration)
        .Enrich.FromLogContext()
        .WriteTo.Console(outputTemplate: "[{Timestamp:HH:mm:ss} {Level:u3}] {Message:lj} {Properties:j}{NewLine}{Exception}");
});

// 1. Tầng Infrastructure Server (EF Core + PostgreSQL + Identity + JWT)
builder.Services.AddServerInfrastructure(builder.Configuration);

// 2. Đăng ký toàn bộ FluentValidation validators từ VinaFlash.Application
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

// 3. Controllers, Caching, Global Exception Handling & ProblemDetails
builder.Services.AddControllers();
builder.Services.AddMemoryCache();
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<GlobalExceptionHandler>();

// 4. Rate Limiting (bảo vệ login & submit attempt khỏi brute-force / spam XP)
bool isTestingEnv = builder.Environment.IsEnvironment("Testing");
if (!isTestingEnv)
{
    builder.Services.AddHostedService<VinaFlash.Infrastructure.Server.Services.LeagueWeeklySettlementBackgroundService>();
}
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    options.AddPolicy("auth-login", httpContext =>
        isTestingEnv
            ? RateLimitPartition.GetNoLimiter("testing")
            : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 10,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

    options.AddPolicy("attempt-submit", httpContext =>
        isTestingEnv
            ? RateLimitPartition.GetNoLimiter("testing")
            : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User?.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

    options.AddPolicy("shop-purchase", httpContext =>
        isTestingEnv
            ? RateLimitPartition.GetNoLimiter("testing")
            : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User?.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

    options.AddPolicy("speaking-assess", httpContext =>
        isTestingEnv
            ? RateLimitPartition.GetNoLimiter("testing")
            : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User?.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 30,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));

    options.AddPolicy("friend-search", httpContext =>
        isTestingEnv
            ? RateLimitPartition.GetNoLimiter("testing")
            : RateLimitPartition.GetFixedWindowLimiter(
                partitionKey: httpContext.User?.Identity?.Name ?? httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                factory: _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = 20,
                    Window = TimeSpan.FromMinutes(1),
                    QueueLimit = 0
                }));
});

// 5. CORS có kiểm soát theo cấu hình
var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options =>
{
    options.AddPolicy("DefaultCors", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
                  .AllowAnyHeader()
                  .AllowAnyMethod();
        }
    });
});

// 6. Swagger / OpenAPI hỗ trợ nút Authorize nhập JWT Bearer token
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "VinaFlash API",
        Version = "v1",
        Description = "Backend API cho ứng dụng học tiếng Anh VinaFlash (Lộ trình học + Flashcard SM-2 + Gamification + Sync offline-first)."
    });

    var jwtScheme = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Nhập JWT Bearer token (chỉ cần dán chuỗi token, không cần gõ chữ 'Bearer ').",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference
        {
            Type = ReferenceType.SecurityScheme,
            Id = "Bearer"
        }
    };

    options.AddSecurityDefinition("Bearer", jwtScheme);
    options.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        { jwtScheme, Array.Empty<string>() }
    });
});

var app = builder.Build();

// CLI subcommand: tạo tài khoản Admin đầu tiên trực tiếp từ terminal (không hard-code mật khẩu)
// Ví dụ: dotnet run --project src/VinaFlash.Api -- seed-admin --email admin@vinaflash.vn --password "..."
if (args.Length > 0 && string.Equals(args[0], "seed-admin", StringComparison.OrdinalIgnoreCase))
{
    if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
    {
        using var scope = app.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();
    }

    int exitCode = await AdminCliSeeder.RunCliAsync(app.Services, args.Skip(1).ToArray());
    Environment.ExitCode = exitCode;
    return;
}

app.UseExceptionHandler();

if (!app.Environment.IsEnvironment("Testing"))
{
    app.UseSerilogRequestLogging();

    try
    {
        if (app.Configuration.GetValue<bool>("Database:AutoMigrate"))
        {
            using var scope = app.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await db.Database.MigrateAsync();
        }

        await RoleSeeder.SeedRolesAsync(app.Services);
        await SampleCourseSeeder.SeedAsync(app.Services);
        await ShopSeeder.SeedAsync(app.Services);
        await PracticeTagSeeder.SeedAsync(app.Services);
        await AvatarSeeder.SeedAsync(app.Services);
        await QuestAndMedalSeeder.SeedAsync(app.Services);
        await SeasonalEventSeeder.SeedAsync(app.Services);
        await RichContentSeeder.SeedAsync(app.Services);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Chưa thể khởi tạo Database/Roles/SampleCourse (hãy kiểm tra kết nối PostgreSQL).");
    }
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("DefaultCors");
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Ok(new { status = "healthy", utcNow = DateTime.UtcNow }))
   .AllowAnonymous();

app.MapGet("/health/ready", async (AppDbContext db, CancellationToken ct) =>
{
    bool dbReady = await db.Database.CanConnectAsync(ct);
    var payload = new
    {
        status = dbReady ? "ready" : "degraded",
        database = dbReady ? "ok" : "unreachable",
        utcNow = DateTime.UtcNow
    };
    return dbReady ? Results.Ok(payload) : Results.Json(payload, statusCode: StatusCodes.Status503ServiceUnavailable);
}).AllowAnonymous();

app.MapControllers();

app.Run();

// Cho phép WebApplicationFactory<Program> trong project VinaFlash.Tests truy cập
public partial class Program;
