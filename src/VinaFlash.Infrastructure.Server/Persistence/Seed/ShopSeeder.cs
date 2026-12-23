using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Economy;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed danh mục vật phẩm Shop mặc định và công thức kinh tế (AppSetting) idempotent.
/// </summary>
public static class ShopSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        bool hasFormulaSetting = await db.AppSettings
            .AsNoTracking()
            .AnyAsync(s => s.Key == EconomyFormulaSettings.AppSettingKey, ct);

        if (!hasFormulaSetting)
        {
            db.AppSettings.Add(new AppSetting
            {
                Key = EconomyFormulaSettings.AppSettingKey,
                ValueJson = JsonSerializer.Serialize(EconomyFormulaSettings.Default),
                Description = "Công thức thưởng Xu/Kim cương và trần nhận Xu theo ngày.",
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        var defaultItems = new ShopItem[]
        {
            new()
            {
                Code = "streak_freeze",
                Name = "Khiên bảo vệ chuỗi",
                Description = "Tự động bảo vệ chuỗi ngày học của bạn khi lỡ quên học đúng 1 ngày.",
                Category = ShopItemCategory.StreakFreeze,
                Currency = CurrencyType.Coin,
                Price = 200,
                MaxPerUser = null,
                MaxOwnedQuantity = 2,
                DurationMinutes = null,
                IconKey = "streak_freeze",
                IsActive = true,
                SortOrder = 1,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "xp_boost_15m",
                Name = "Tăng tốc XP (15 phút)",
                Description = "Nhận thêm điểm kinh nghiệm trong 15 phút luyện tập tập trung.",
                Category = ShopItemCategory.XpBoost,
                Currency = CurrencyType.Coin,
                Price = 150,
                MaxPerUser = null,
                MaxOwnedQuantity = 5,
                DurationMinutes = 15,
                IconKey = "xp_boost",
                IsActive = true,
                SortOrder = 2,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "title_diligent_bee",
                Name = "Danh hiệu \"Ong Chăm Chỉ\"",
                Description = "Hiển thị danh hiệu nổi bật trên hồ sơ học tập của bạn.",
                Category = ShopItemCategory.Title,
                Currency = CurrencyType.Coin,
                Price = 250,
                MaxPerUser = 1,
                MaxOwnedQuantity = 1,
                DurationMinutes = null,
                IconKey = "title_badge",
                IsActive = true,
                SortOrder = 3,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "frame_golden_lotus",
                Name = "Khung Sen Vàng",
                Description = "Khung đại diện ánh vàng đặc biệt dành cho người học kiên trì.",
                Category = ShopItemCategory.Frame,
                Currency = CurrencyType.Gem,
                Price = 25,
                MaxPerUser = 1,
                MaxOwnedQuantity = 1,
                DurationMinutes = null,
                IconKey = "frame_gold",
                IsActive = true,
                SortOrder = 4,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "avatar_conical_hat",
                Name = "Nón Lá VinaFlash",
                Description = "Phụ kiện nón lá truyền thống tự thiết kế cho nhân vật của bạn.",
                Category = ShopItemCategory.AvatarPart,
                Currency = CurrencyType.Gem,
                Price = 20,
                MaxPerUser = 1,
                MaxOwnedQuantity = 1,
                DurationMinutes = null,
                IconKey = "avatar_hat",
                IsActive = true,
                SortOrder = 5,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "gift_lucky_coins",
                Name = "Hộp Xu May Mắn",
                Description = "Món quà nhỏ gửi tặng bạn bè: người nhận mở ra được 20 Xu học tập.",
                Category = ShopItemCategory.Gift,
                Currency = CurrencyType.Coin,
                Price = 30,
                MaxPerUser = null,
                MaxOwnedQuantity = 10,
                DurationMinutes = null,
                IconKey = "gift_coins",
                IsActive = true,
                SortOrder = 6,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "gift_cheer_coffee",
                Name = "Ly Cà Phê Cố Lên",
                Description = "Cổ vũ bạn bè giữ streak: người nhận mở ra được 35 Xu học tập.",
                Category = ShopItemCategory.Gift,
                Currency = CurrencyType.Coin,
                Price = 50,
                MaxPerUser = null,
                MaxOwnedQuantity = 10,
                DurationMinutes = null,
                IconKey = "gift_coffee",
                IsActive = true,
                SortOrder = 7,
                CreatedAt = now,
                UpdatedAt = now
            },
            new()
            {
                Code = "gift_xp_boost",
                Name = "Hộp Quà Tăng Tốc XP",
                Description = "Tặng bạn 1 vật phẩm Tăng tốc XP (15 phút) cho buổi học kế tiếp.",
                Category = ShopItemCategory.Gift,
                Currency = CurrencyType.Coin,
                Price = 120,
                MaxPerUser = null,
                MaxOwnedQuantity = 5,
                DurationMinutes = 15,
                IconKey = "gift_boost",
                IsActive = true,
                SortOrder = 8,
                CreatedAt = now,
                UpdatedAt = now
            }
        };

        var existingCodes = (await db.ShopItems
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(i => i.Code)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var item in defaultItems)
        {
            if (!existingCodes.Contains(item.Code))
            {
                db.ShopItems.Add(item);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
