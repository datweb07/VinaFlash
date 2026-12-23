using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed sự kiện theo mùa mẫu (Giáng sinh đang mở + Tết Nguyên đán sắp mở) idempotent.
/// </summary>
public static class SeasonalEventSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        bool hasXmas = await db.SeasonalEvents.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(e => e.Code == "xmas_winter_2026", ct);

        if (!hasXmas)
        {
            var xmas = new SeasonalEvent
            {
                Code = "xmas_winter_2026",
                Name = "Giáng sinh An lành",
                Description = "Học mỗi ngày thu thập Bông Tuyết để mở bậc thưởng và đổi quà mùa đông giới hạn!",
                StartsAtUtc = now.AddDays(-5),
                EndsAtUtc = now.AddDays(25),
                TimeZoneId = "Asia/Ho_Chi_Minh",
                Priority = 20,
                Status = SeasonalEventStatus.Active,
                IsEmergencyDisabled = false,
                CurrencyCode = "snowflake",
                CurrencyName = "Bông Tuyết",
                CurrencyEmoji = "❄️",
                BannerTitle = "Mùa Giáng sinh VinaFlash",
                BannerSubtitle = "Thu thập Bông Tuyết đổi quà mùa đông!",
                AccentHexLight = "#B91C1C",
                AccentHexDark = "#4ADE80",
                SurfaceTintHexLight = "#FEF2F2",
                SurfaceTintHexDark = "#1F2937",
                MascotHatKey = "santa_hat",
                SoundThemeKey = "bells",
                CreatedAt = now,
                UpdatedAt = now
            };

            xmas.Tasks.Add(new EventTask
            {
                Code = "xmas_lesson_1",
                Title = "Khởi động mùa đông",
                Description = "Hoàn thành 1 bài học trong thời gian sự kiện.",
                RuleType = EventTaskRuleType.LessonsCompleted,
                TargetValue = 1,
                CurrencyReward = 15,
                SortOrder = 1,
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.Tasks.Add(new EventTask
            {
                Code = "xmas_xp_50",
                Title = "Thắp sáng cây thông",
                Description = "Kiếm đủ 50 XP trong sự kiện Giáng sinh.",
                RuleType = EventTaskRuleType.XpEarned,
                TargetValue = 50,
                CurrencyReward = 25,
                SortOrder = 2,
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.Tasks.Add(new EventTask
            {
                Code = "xmas_perfect_1",
                Title = "Ngôi sao hoàn hảo",
                Description = "Hoàn thành 1 bài học đạt độ chính xác 100%.",
                RuleType = EventTaskRuleType.PerfectLessons,
                TargetValue = 1,
                CurrencyReward = 30,
                SortOrder = 3,
                CreatedAt = now,
                UpdatedAt = now
            });

            xmas.RewardTiers.Add(new EventRewardTier
            {
                TierOrder = 1,
                RequiredCurrency = 15,
                Title = "Mốc 1: Hộp Quà Ấm Áp",
                RewardKind = EventRewardKind.Coins,
                RewardAmount = 30,
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.RewardTiers.Add(new EventRewardTier
            {
                TierOrder = 2,
                RequiredCurrency = 40,
                Title = "Mốc 2: Kim Cương Tuyết",
                RewardKind = EventRewardKind.Gems,
                RewardAmount = 5,
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.RewardTiers.Add(new EventRewardTier
            {
                TierOrder = 3,
                RequiredCurrency = 70,
                Title = "Mốc 3: Kho Báu Giáng Sinh",
                RewardKind = EventRewardKind.Gems,
                RewardAmount = 10,
                CreatedAt = now,
                UpdatedAt = now
            });

            xmas.ShopItems.Add(new EventShopItem
            {
                Code = "xmas_coin_pack",
                Name = "Túi Xu Giáng Sinh",
                Description = "Đổi 15 Bông Tuyết lấy 25 Xu học tập.",
                CostEventCurrency = 15,
                MaxPurchasesPerUser = 3,
                SortOrder = 1,
                RewardKind = EventRewardKind.Coins,
                RewardAmount = 25,
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.ShopItems.Add(new EventShopItem
            {
                Code = "xmas_streak_freeze",
                Name = "Khiên Bảo Vệ Chuỗi Mùa Đông",
                Description = "Đổi 30 Bông Tuyết lấy 1 Khiên bảo vệ chuỗi (giữ vĩnh viễn trong túi đồ).",
                CostEventCurrency = 30,
                MaxPurchasesPerUser = 1,
                SortOrder = 2,
                RewardKind = EventRewardKind.ShopItem,
                RewardAmount = 1,
                RewardItemCode = "streak_freeze",
                CreatedAt = now,
                UpdatedAt = now
            });
            xmas.ShopItems.Add(new EventShopItem
            {
                Code = "xmas_gem_box",
                Name = "Hộp Kim Cương Lễ Hội",
                Description = "Đổi 45 Bông Tuyết lấy 5 Kim cương.",
                CostEventCurrency = 45,
                MaxPurchasesPerUser = 1,
                SortOrder = 3,
                RewardKind = EventRewardKind.Gems,
                RewardAmount = 5,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.SeasonalEvents.Add(xmas);
        }

        bool hasTet = await db.SeasonalEvents.IgnoreQueryFilters().AsNoTracking()
            .AnyAsync(e => e.Code == "tet_nguyen_dan_2027", ct);

        if (!hasTet)
        {
            db.SeasonalEvents.Add(new SeasonalEvent
            {
                Code = "tet_nguyen_dan_2027",
                Name = "Tết Nguyên đán Sum vầy",
                Description = "Học mỗi ngày gom Bánh Chưng nhận Lì Xì và phụ kiện du xuân!",
                StartsAtUtc = now.AddDays(30),
                EndsAtUtc = now.AddDays(50),
                TimeZoneId = "Asia/Ho_Chi_Minh",
                Priority = 50,
                Status = SeasonalEventStatus.Scheduled,
                IsEmergencyDisabled = false,
                CurrencyCode = "banh_chung",
                CurrencyName = "Bánh Chưng",
                CurrencyEmoji = "🧧",
                BannerTitle = "Du Xuân cùng VinaFlash",
                BannerSubtitle = "Học mỗi ngày gom Bánh Chưng nhận Lì Xì!",
                AccentHexLight = "#B91C1C",
                AccentHexDark = "#FACC15",
                SurfaceTintHexLight = "#FFFBEB",
                SurfaceTintHexDark = "#2B1818",
                MascotHatKey = "tet_non_la",
                SoundThemeKey = "tet_drum",
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await db.SaveChangesAsync(ct);
    }
}
