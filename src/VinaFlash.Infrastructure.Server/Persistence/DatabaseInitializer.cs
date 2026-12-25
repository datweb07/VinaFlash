using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence.Seed;

namespace VinaFlash.Infrastructure.Server.Persistence;

/// <summary>
/// Chạy migration và nạp dữ liệu gốc. Production gọi qua lệnh "migrate" ở bước CI, không chạy lúc khởi động.
/// </summary>
public static class DatabaseInitializer
{
    /// <summary>Tăng số này mỗi khi sửa nội dung trong bất kỳ seeder nào, nếu không dữ liệu mới sẽ không được nạp.
    /// Sửa câu hỏi đã phát hành thì thêm dấu vân tay của bản cũ vào superseded-questions.json (xem QuestionFingerprint).</summary>
    public const int SeedVersion = 4;

    public const string SeedVersionKey = "system.seed.version";

    public static async Task MigrateAndSeedAsync(IServiceProvider services, ILogger logger, CancellationToken ct = default)
    {
        using (var scope = services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var pending = (await db.Database.GetPendingMigrationsAsync(ct)).ToList();
            logger.LogInformation("Có {Count} migration cần chạy: {Migrations}", pending.Count, pending);
            await db.Database.MigrateAsync(ct);
        }

        bool seeded = await SeedIfChangedAsync(services, ct);
        logger.LogInformation(
            seeded ? "Đã nạp dữ liệu gốc phiên bản {Version}." : "Dữ liệu gốc đã ở phiên bản {Version}, bỏ qua.",
            SeedVersion);
    }

    /// <summary>
    /// Bản mới mà database chưa migrate thì dừng ngay, Render sẽ giữ nguyên bản cũ đang chạy.
    /// Database không kết nối được (Neon đang ngủ, hết hạn mức) thì chỉ cảnh báo để /health vẫn trả lời.
    /// </summary>
    public static async Task EnsureNoPendingMigrationsAsync(IServiceProvider services, ILogger logger)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        if (!db.Database.IsNpgsql()) return;

        List<string> pending;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20));
            pending = (await db.Database.GetPendingMigrationsAsync(timeout.Token)).ToList();
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Không kiểm tra được trạng thái migration vì database chưa phản hồi. API vẫn khởi động.");
            return;
        }

        if (pending.Count > 0)
        {
            throw new InvalidOperationException(
                $"Database còn {pending.Count} migration chưa chạy ({string.Join(", ", pending)}). " +
                "Hãy chạy lệnh \"migrate\" (xem docs/BAN_GIAO.md) rồi triển khai lại.");
        }
    }

    /// <returns>true nếu đã chạy seeder, false nếu database đã ở đúng phiên bản.</returns>
    public static async Task<bool> SeedIfChangedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        if (await ReadSeedVersionAsync(services, ct) >= SeedVersion) return false;

        await RoleSeeder.SeedRolesAsync(services);
        await SampleCourseSeeder.SeedAsync(services, ct);
        await ShopSeeder.SeedAsync(services, ct);
        await TopUpSeeder.SeedAsync(services, ct);
        await RichContentSeeder.SeedAsync(services, ct);
        await PracticeTagSeeder.SeedAsync(services, ct);
        await AvatarSeeder.SeedAsync(services, ct);
        await QuestAndMedalSeeder.SeedAsync(services, ct);
        await SeasonalEventSeeder.SeedAsync(services, ct);

        // Ghi phiên bản sau cùng: seeder nào lỗi giữa chừng thì lần sau chạy lại từ đầu (mọi seeder đều chạy lại được).
        await WriteSeedVersionAsync(services, ct);
        return true;
    }

    private static async Task<int> ReadSeedVersionAsync(IServiceProvider services, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var raw = await db.AppSettings.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.Key == SeedVersionKey)
            .Select(s => s.ValueJson)
            .FirstOrDefaultAsync(ct);
        return int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out var version) ? version : 0;
    }

    private static async Task WriteSeedVersionAsync(IServiceProvider services, CancellationToken ct)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        var value = SeedVersion.ToString(CultureInfo.InvariantCulture);
        var setting = await db.AppSettings.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.Key == SeedVersionKey, ct);
        if (setting is null)
        {
            db.AppSettings.Add(new AppSetting
            {
                Key = SeedVersionKey,
                ValueJson = value,
                Description = "Phiên bản dữ liệu gốc đã nạp. Hệ thống tự cập nhật, không sửa tay.",
                CreatedAt = now,
                UpdatedAt = now
            });
        }
        else
        {
            setting.ValueJson = value;
            setting.IsDeleted = false;
            setting.MarkUpdated(now);
        }

        await db.SaveChangesAsync(ct);
    }
}
