using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Application.Events;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Giáng sinh 2026 và Tết Đinh Mùi 2027 với ngày cố định theo giờ Việt Nam.
/// Bản ghi đã có ở production được bổ sung đúng một lần (đánh dấu trong app_settings),
/// nên không ghi đè những gì quản trị viên sửa về sau và không mất tiến độ người học.
/// </summary>
public static class SeasonalEventSeeder
{
    private const string Marker = "events.content.v2";

    public const string XmasCode = "xmas_winter_2026";
    public const string TetCode = "tet_nguyen_dan_2027";

    /// <summary>Nội dung một sự kiện. Tách riêng để kiểm tra phép tính cân bằng.</summary>
    public sealed record Plan(
        DateTime FirstDayLocal,
        DateTime LastDayLocal,
        IReadOnlyList<AdminEventTaskInput> Tasks,
        IReadOnlyList<AdminEventTierInput> Tiers,
        IReadOnlyList<AdminEventDailyGiftInput> DailyGifts,
        IReadOnlyList<AdminEventShopItemInput> Shop)
    {
        public int Days => (int)(LastDayLocal - FirstDayLocal).TotalDays + 1;
    }

    public static readonly Plan Xmas = new(
        new DateTime(2026, 12, 15), new DateTime(2027, 1, 3),
        [
            new("xmas_lesson_1", "Khởi động mùa đông", "Hoàn thành 1 bài học.", EventTaskRuleType.LessonsCompleted, 1, 15),
            new("xmas_xp_50", "Thắp sáng cây thông", "Kiếm đủ 50 XP.", EventTaskRuleType.XpEarned, 50, 25),
            new("xmas_perfect_1", "Ngôi sao hoàn hảo", "Hoàn thành 1 bài đúng tất cả.", EventTaskRuleType.PerfectLessons, 1, 30)
        ],
        [
            new(1, 15, "Đèn cửa sổ", EventRewardKind.Coins, 30, null),
            new(2, 40, "Tuyết rơi", EventRewardKind.Gems, 5, null),
            new(3, 70, "Cây thông", EventRewardKind.Gems, 10, null),
            new(4, 200, "Chợ đêm", EventRewardKind.ShopItem, 1, "streak_freeze"),
            new(5, 350, "Ngôi sao trên đỉnh", EventRewardKind.AvatarPart, 1, "hat_santa")
        ],
        [new(1, 1, 5), new(2, 2, 5), new(3, 3, 10)],
        [
            new("xmas_coin_pack", "Túi xu Giáng sinh", "25 xu học tập.", 15, 3, EventRewardKind.Coins, 25, null),
            new("xmas_streak_freeze", "Khiên chuỗi mùa đông", "1 khiên bảo vệ chuỗi.", 30, 1, EventRewardKind.ShopItem, 1, "streak_freeze"),
            new("xmas_gem_box", "Hộp kim cương lễ hội", "5 kim cương.", 45, 1, EventRewardKind.Gems, 5, null),
            new("xmas_title", "Danh hiệu Bạn của Tuyết", "Hiện dưới tên trên hồ sơ.", 60, 1, EventRewardKind.Title, 1, "title_snow_friend")
        ]);

    public static readonly Plan Tet = new(
        new DateTime(2027, 2, 1), new DateTime(2027, 2, 12),
        [
            new("tet_lesson_1", "Khai bút đầu xuân", "Hoàn thành 1 bài học.", EventTaskRuleType.LessonsCompleted, 1, 15),
            new("tet_lesson_5", "Du xuân năm bài", "Hoàn thành 5 bài học.", EventTaskRuleType.LessonsCompleted, 5, 25),
            new("tet_perfect_3", "Ba lộc đầu năm", "Hoàn thành 3 bài đúng tất cả.", EventTaskRuleType.PerfectLessons, 3, 40)
        ],
        [
            new(1, 30, "Quét sân", EventRewardKind.Coins, 30, null),
            new(2, 70, "Cành mai nở", EventRewardKind.Gems, 5, null),
            new(3, 120, "Câu đối", EventRewardKind.ShopItem, 1, "streak_freeze"),
            new(4, 180, "Nồi bánh chưng", EventRewardKind.Title, 1, "title_spring_guest"),
            new(5, 240, "Pháo hoa", EventRewardKind.AvatarPart, 1, "hat_khan_dong")
        ],
        [new(1, 1, 5), new(2, 2, 5), new(3, 3, 10)],
        [
            new("tet_coin_pack", "Lì xì xu", "25 xu học tập.", 15, 3, EventRewardKind.Coins, 25, null),
            new("tet_streak_freeze", "Khiên chuỗi ngày Tết", "1 khiên bảo vệ chuỗi.", 30, 1, EventRewardKind.ShopItem, 1, "streak_freeze"),
            new("tet_gem_box", "Phong bao kim cương", "5 kim cương.", 45, 1, EventRewardKind.Gems, 5, null),
            new("tet_coin_big", "Lì xì đại cát", "60 xu học tập.", 60, 2, EventRewardKind.Coins, 60, null)
        ]);

    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        await SeedRewardsAsync(db, now, ct);
        if (await db.AppSettings.AsNoTracking().AnyAsync(s => s.Key == Marker, ct)) return;

        await ApplyAsync(db, XmasCode, Xmas, now, ct, () => new SeasonalEvent
        {
            Name = "Giáng sinh An lành",
            Description = "Thắp sáng thị trấn đêm tuyết và đổi quà mùa đông.",
            Priority = 20,
            Status = SeasonalEventStatus.Active,
            CurrencyCode = "snowflake", CurrencyName = "Bông Tuyết", CurrencyEmoji = "❄️",
            BannerTitle = "Đêm Giáng sinh", BannerSubtitle = "Học mỗi ngày để thắp sáng thị trấn.",
            AccentHexLight = "#B91C1C", AccentHexDark = "#4ADE80",
            SurfaceTintHexLight = "#FEF2F2", SurfaceTintHexDark = "#1F2937",
            MascotHatKey = "santa_hat", SoundThemeKey = "bells"
        });
        await ApplyAsync(db, TetCode, Tet, now, ct, () => new SeasonalEvent
        {
            Name = "Tết Đinh Mùi Sum vầy",
            Description = "Dọn sân, đón mai, gói bánh và xem pháo hoa.",
            Priority = 50,
            Status = SeasonalEventStatus.Scheduled,
            CurrencyCode = "banh_chung", CurrencyName = "Bánh Chưng", CurrencyEmoji = "🧧",
            BannerTitle = "Du Xuân cùng VinaFlash", BannerSubtitle = "Học mỗi ngày gom bánh chưng đón Tết.",
            AccentHexLight = "#B91C1C", AccentHexDark = "#FACC15",
            SurfaceTintHexLight = "#FFFBEB", SurfaceTintHexDark = "#2B1818",
            MascotHatKey = "tet_non_la", SoundThemeKey = "tet_drum"
        });

        db.AppSettings.Add(new AppSetting { Key = Marker, ValueJson = "true", Description = "Đã bổ sung nội dung sự kiện", CreatedAt = now, UpdatedAt = now });
        await db.SaveChangesAsync(ct);
    }

    private static async Task ApplyAsync(
        AppDbContext db, string code, Plan plan, DateTime now, CancellationToken ct, Func<SeasonalEvent> create)
    {
        var ev = await db.SeasonalEvents.IgnoreQueryFilters()
            .Include(e => e.Tasks).Include(e => e.RewardTiers).Include(e => e.ShopItems).Include(e => e.DailyGifts)
            .AsSplitQuery()
            .FirstOrDefaultAsync(e => e.Code == code, ct);
        if (ev is null)
        {
            ev = create();
            (ev.Code, ev.TimeZoneId, ev.CreatedAt) = (code, "Asia/Ho_Chi_Minh", now);
            db.SeasonalEvents.Add(ev);
        }

        ev.StartsAtUtc = SeasonalEventPolicy.ConvertLocalWallClockToUtc(plan.FirstDayLocal, ev.TimeZoneId);
        ev.EndsAtUtc = SeasonalEventPolicy.ConvertLocalWallClockToUtc(plan.LastDayLocal.AddDays(1), ev.TimeZoneId);
        ev.UpdatedAt = now;

        // Chỉ thêm phần còn thiếu: mốc và nhiệm vụ người học đã nhận được giữ nguyên
        foreach (var (input, index) in plan.Tasks.Select((t, i) => (t, i)))
        {
            if (ev.Tasks.Any(t => t.Code == input.Code)) continue;
            Add(db, new EventTask
            {
                SeasonalEventId = ev.Id, Code = input.Code, Title = input.Title, Description = input.Description,
                RuleType = input.RuleType, TargetValue = input.TargetValue, CurrencyReward = input.CurrencyReward,
                SortOrder = index + 1, CreatedAt = now, UpdatedAt = now
            }, ev.Tasks);
        }

        foreach (var input in plan.Tiers)
        {
            var existing = ev.RewardTiers.FirstOrDefault(t => t.TierOrder == input.TierOrder);
            if (existing is not null)
            {
                existing.Title = input.Title; // tên mới theo từng lớp của bức tranh
                continue;
            }

            Add(db, new EventRewardTier
            {
                SeasonalEventId = ev.Id, TierOrder = input.TierOrder, RequiredCurrency = input.RequiredCurrency,
                Title = input.Title, RewardKind = input.RewardKind, RewardAmount = input.RewardAmount,
                RewardItemCode = input.RewardItemCode, CreatedAt = now, UpdatedAt = now
            }, ev.RewardTiers);
        }

        foreach (var input in plan.DailyGifts)
        {
            if (ev.DailyGifts.Any(g => g.Step == input.Step)) continue;
            Add(db, new EventDailyGift
            {
                SeasonalEventId = ev.Id, Step = input.Step, RequiredLessons = input.RequiredLessons,
                CurrencyReward = input.CurrencyReward, CreatedAt = now, UpdatedAt = now
            }, ev.DailyGifts);
        }

        foreach (var (input, index) in plan.Shop.Select((s, i) => (s, i)))
        {
            if (ev.ShopItems.Any(s => s.Code == input.Code)) continue;
            Add(db, new EventShopItem
            {
                SeasonalEventId = ev.Id, Code = input.Code, Name = input.Name, Description = input.Description,
                CostEventCurrency = input.CostEventCurrency, MaxPurchasesPerUser = input.MaxPurchasesPerUser,
                RewardKind = input.RewardKind, RewardAmount = input.RewardAmount, RewardItemCode = input.RewardItemCode,
                SortOrder = index + 1, CreatedAt = now, UpdatedAt = now
            }, ev.ShopItems);
        }
    }

    // Id đã gán sẵn nên phải Add tường minh, nếu không EF coi là bản ghi cũ
    private static void Add<T>(AppDbContext db, T entity, ICollection<T> list) where T : class
    {
        list.Add(entity);
        db.Add(entity);
    }

    /// <summary>
    /// Trang phục và danh hiệu chỉ có từ sự kiện. Quyền sở hữu ghi bằng một món ẩn trong túi đồ
    /// (IsActive = false nên không bán ở cửa hàng).
    /// </summary>
    private static async Task SeedRewardsAsync(AppDbContext db, DateTime now, CancellationToken ct)
    {
        foreach (var (code, shopCode, name, asset, color, trim, order) in new[]
                 {
                     ("hat_santa", "event_hat_santa", "Mũ Ông Già Noel", "hat_santa", "#E5393F", "#FFFFFF", 20),
                     ("hat_khan_dong", "event_hat_khan_dong", "Khăn đóng ngày Tết", "hat_khan_dong", "#B91C1C", "#FFC800", 21)
                 })
        {
            await HiddenItemAsync(db, shopCode, name, ShopItemCategory.AvatarPart, now, ct);
            if (!await db.AvatarParts.IgnoreQueryFilters().AnyAsync(p => p.Code == code, ct))
            {
                db.AvatarParts.Add(new AvatarPart
                {
                    Code = code, Name = name, Layer = AvatarLayerType.Hat, AssetKey = asset,
                    PrimaryColorHex = color, SecondaryColorHex = trim, UnlockSource = AvatarUnlockSource.Event,
                    ShopItemCode = shopCode, SortOrder = order, CreatedAt = now, UpdatedAt = now
                });
            }
        }

        foreach (var (code, shopCode, name, order) in new[]
                 {
                     ("title_snow_friend", "event_title_snow", "Bạn của Tuyết", 20),
                     ("title_spring_guest", "event_title_spring", "Khách Du Xuân", 21)
                 })
        {
            await HiddenItemAsync(db, shopCode, name, ShopItemCategory.Title, now, ct);
            if (!await db.ProfileTitles.IgnoreQueryFilters().AnyAsync(t => t.Code == code, ct))
            {
                db.ProfileTitles.Add(new ProfileTitle
                {
                    Code = code, Name = name, Description = "Danh hiệu từ sự kiện theo mùa.",
                    UnlockSource = AvatarUnlockSource.Event, ShopItemCode = shopCode, SortOrder = order,
                    CreatedAt = now, UpdatedAt = now
                });
            }
        }

        await db.SaveChangesAsync(ct);
    }

    private static async Task HiddenItemAsync(
        AppDbContext db, string code, string name, ShopItemCategory category, DateTime now, CancellationToken ct)
    {
        if (await db.ShopItems.IgnoreQueryFilters().AnyAsync(i => i.Code == code, ct)) return;
        db.ShopItems.Add(new ShopItem
        {
            Code = code, Name = name, Description = "Phần thưởng sự kiện.", Category = category,
            Currency = CurrencyType.Coin, Price = 0, MaxPerUser = 1, IsActive = false, CreatedAt = now, UpdatedAt = now
        });
    }
}
