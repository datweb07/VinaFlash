using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>Các gói nạp khởi đầu. Đã có rồi thì không đụng tới, vì quản trị viên có thể đã sửa giá.</summary>
public static class TopUpSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;
        // Vật phẩm bằng kim cương hiện giá 20 đến 25, nên gói nhỏ nhất mua được khoảng 4 món; gói lớn rẻ hơn tính theo mỗi viên
        TopUpPackage[] packages =
        [
            new() { Code = "small", Name = "Túi nhỏ", PriceVnd = 19_000, Gems = 100, SortOrder = 1 },
            new() { Code = "medium", Name = "Túi vừa", PriceVnd = 49_000, Gems = 280, SortOrder = 2 },
            new() { Code = "large", Name = "Rương lớn", PriceVnd = 99_000, Gems = 600, SortOrder = 3 },
            new() { Code = "test", Name = "Gói thử của quản trị", PriceVnd = 2_000, Gems = 1, SortOrder = 99, AdminOnly = true },
            // Chỉ hiện khi quản trị viên bật bán gói trong cấu hình planRules
            new() { Code = "pro-30", Name = "Pro 1 tháng", Kind = ProductKind.Plan, Tier = PlanTier.Pro, DurationDays = 30, PriceVnd = 49_000, SortOrder = 11 },
            new() { Code = "pro-365", Name = "Pro 1 năm", Kind = ProductKind.Plan, Tier = PlanTier.Pro, DurationDays = 365, PriceVnd = 399_000, SortOrder = 12 },
            new() { Code = "max-30", Name = "Max 1 tháng", Kind = ProductKind.Plan, Tier = PlanTier.Max, DurationDays = 30, PriceVnd = 99_000, SortOrder = 21 },
            new() { Code = "max-365", Name = "Max 1 năm", Kind = ProductKind.Plan, Tier = PlanTier.Max, DurationDays = 365, PriceVnd = 799_000, SortOrder = 22 }
        ];

        var existing = await db.TopUpPackages.IgnoreQueryFilters().Select(p => p.Code).ToListAsync(ct);
        foreach (var package in packages.Where(p => !existing.Contains(p.Code)))
        {
            package.CreatedAt = package.UpdatedAt = now;
            db.TopUpPackages.Add(package);
        }

        await db.SaveChangesAsync(ct);
    }
}
