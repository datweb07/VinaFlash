using FluentValidation;
using Microsoft.OpenApi;
using Serilog;
using VinaFlash.Api.Middleware;
using VinaFlash.Api.Startup;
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
builder.Services.AddSingleton(new VinaFlash.Application.Diagnostics.ErrorReporter(
    builder.Configuration["Sentry:Dsn"], $"vinaflash-api@{typeof(Program).Assembly.GetName().Version}", builder.Environment.EnvironmentName, "api"));

// Nội dung khóa học là JSON lớn, nén giúp mạng di động tải nhanh hơn. API không dùng cookie nên bật cho HTTPS an toàn.
builder.Services.AddResponseCompression(options => options.EnableForHttps = true);

// 4. Giới hạn tần suất (tắt trong môi trường Testing để bộ test tích hợp không bị chặn)
bool isTestingEnv = builder.Environment.IsEnvironment("Testing");
builder.Services.AddVinaFlashRateLimiting(disabled: isTestingEnv);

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

    options.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Nhập JWT Bearer token (chỉ cần dán chuỗi token, không cần gõ chữ 'Bearer ').",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });
    options.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = []
    });
});

var app = builder.Build();

if (!isTestingEnv)
{
    StartupConfigurationGuard.EnsureValid(app.Configuration, app.Environment);
    StartupConfigurationGuard.LogDisabledServices(app.Configuration, app.Logger);
}

bool autoMigrate = app.Configuration.GetValue<bool>("Database:AutoMigrate");

// Lệnh "migrate": chạy migration + nạp dữ liệu gốc rồi thoát. Bước CI gọi lệnh này TRƯỚC khi triển khai bản mới.
if (args.Length > 0 && string.Equals(args[0], "migrate", StringComparison.OrdinalIgnoreCase))
{
    await DatabaseInitializer.MigrateAndSeedAsync(app.Services, app.Logger);
    return;
}

// CLI subcommand: tạo tài khoản Admin đầu tiên trực tiếp từ terminal (không hard-code mật khẩu)
// Ví dụ: dotnet run --project src/VinaFlash.Api -- seed-admin --email admin@vinaflash.vn --password "..."
if (args.Length > 0 && string.Equals(args[0], "seed-admin", StringComparison.OrdinalIgnoreCase))
{
    if (autoMigrate)
    {
        await DatabaseInitializer.MigrateAndSeedAsync(app.Services, app.Logger);
    }

    int exitCode = await AdminCliSeeder.RunCliAsync(app.Services, args.Skip(1).ToArray());
    Environment.ExitCode = exitCode;
    return;
}

// Thứ tự bắt buộc: IP thật → xử lý lỗi → CORS → xác thực → giới hạn tần suất → phân quyền.
app.UseTrustedForwardedHeaders();
app.UseExceptionHandler();

if (!isTestingEnv)
{
    app.UseSerilogRequestLogging();

    // Máy dev / Docker Compose bật cờ này. Lỗi thì dừng hẳn: chạy tiếp với database sai cấu trúc còn khó dò hơn.
    if (autoMigrate)
    {
        await DatabaseInitializer.MigrateAndSeedAsync(app.Services, app.Logger);
    }
    else
    {
        await DatabaseInitializer.EnsureNoPendingMigrationsAsync(app.Services, app.Logger);
    }
}

if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseResponseCompression();
app.UseCors("DefaultCors");
app.UseAuthentication();
app.UseRateLimiter();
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
