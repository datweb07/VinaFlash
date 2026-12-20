using EnglishFlash.Application.Validators;
using EnglishFlash.Infrastructure.Server;
using EnglishFlash.Infrastructure.Server.Persistence;
using FluentValidation;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// 1. Tầng Infrastructure Server (EF Core + PostgreSQL + Identity + JWT)
builder.Services.AddServerInfrastructure(builder.Configuration);

// 2. Đăng ký toàn bộ FluentValidation validators từ EnglishFlash.Application
builder.Services.AddValidatorsFromAssemblyContaining<RegisterRequestValidator>();

// 3. Controllers & ProblemDetails
builder.Services.AddControllers();
builder.Services.AddProblemDetails();

// 4. CORS có kiểm soát theo cấu hình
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

// 5. Swagger / OpenAPI hỗ trợ nút Authorize nhập JWT Bearer token
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(options =>
{
    options.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "EnglishFlash API",
        Version = "v1",
        Description = "Backend API cho ứng dụng học từ vựng flashcard EnglishFlash (SM-2 + Sync offline-first)."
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

// Đảm bảo roles User / Admin tồn tại khi khởi động (trừ khi chạy trong môi trường design-time)
if (!app.Environment.IsEnvironment("Testing"))
{
    try
    {
        await RoleSeeder.SeedRolesAsync(app.Services);
    }
    catch (Exception ex)
    {
        app.Logger.LogWarning(ex, "Chưa thể seed Roles (có thể database chưa chạy migration).");
    }
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();
app.UseCors("DefaultCors");
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Cho phép WebApplicationFactory<Program> trong project EnglishFlash.Tests truy cập
public partial class Program;
