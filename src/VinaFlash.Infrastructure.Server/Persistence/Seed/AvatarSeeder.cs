using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Persistence.Seed;

/// <summary>
/// Seed bộ trang phục Avatar 7 lớp và Danh hiệu hồ sơ tự thiết kế cho VinaFlash (idempotent).
/// </summary>
public static class AvatarSeeder
{
    public static async Task SeedAsync(IServiceProvider services, CancellationToken ct = default)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var now = DateTime.UtcNow;

        var parts = new AvatarPart[]
        {
            // 1. Background
            new() { Code = "bg_sky", Name = "Trời Xanh", Layer = AvatarLayerType.Background, AssetKey = "bg_sky", PrimaryColorHex = "#DDF4FF", SecondaryColorHex = "#1CB0F6", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "bg_mint", Name = "Bạc Hà Tươi", Layer = AvatarLayerType.Background, AssetKey = "bg_mint", PrimaryColorHex = "#D7FFB8", SecondaryColorHex = "#58CC02", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "bg_sunset", Name = "Hoàng Hôn Ấm", Layer = AvatarLayerType.Background, AssetKey = "bg_sunset", PrimaryColorHex = "#FFF3DB", SecondaryColorHex = "#FF9600", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 2. Body
            new() { Code = "body_hoodie_green", Name = "Hoodie Xanh Lá", Layer = AvatarLayerType.Body, AssetKey = "body_hoodie", PrimaryColorHex = "#58CC02", SecondaryColorHex = "#58A700", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_polo_blue", Name = "Áo Polo Lam", Layer = AvatarLayerType.Body, AssetKey = "body_polo", PrimaryColorHex = "#1CB0F6", SecondaryColorHex = "#1899D6", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_sweater_gold", Name = "Áo Len Vàng", Layer = AvatarLayerType.Body, AssetKey = "body_sweater", PrimaryColorHex = "#FFC800", SecondaryColorHex = "#E5B200", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 3. Face
            new() { Code = "face_happy", Name = "Nụ Cười Tươi", Layer = AvatarLayerType.Face, AssetKey = "face_happy", PrimaryColorHex = "#FFD8B1", SecondaryColorHex = "#4B4B4B", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wink", Name = "Nháy Mắt Tinh Nghịch", Layer = AvatarLayerType.Face, AssetKey = "face_wink", PrimaryColorHex = "#FFD8B1", SecondaryColorHex = "#4B4B4B", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_focused", Name = "Tập Trung Cao Độ", Layer = AvatarLayerType.Face, AssetKey = "face_focused", PrimaryColorHex = "#F5CBA7", SecondaryColorHex = "#4B4B4B", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 4. Hair
            new() { Code = "hair_short_dark", Name = "Tóc Ngắn Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_short", PrimaryColorHex = "#2C3E50", SecondaryColorHex = "#1A252F", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bob_brown", Name = "Tóc Bob Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_bob", PrimaryColorHex = "#6E473B", SecondaryColorHex = "#4E3229", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_spiky_indigo", Name = "Tóc Dựng Cá Tính", Layer = AvatarLayerType.Hair, AssetKey = "hair_spiky", PrimaryColorHex = "#4B3F72", SecondaryColorHex = "#342B52", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 5. Hat
            new() { Code = "hat_none", Name = "Không đội mũ", Layer = AvatarLayerType.Hat, AssetKey = "none", PrimaryColorHex = "#E5E5E5", SecondaryColorHex = "#AFAFAF", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hat_cap_blue", Name = "Mũ Lưỡi Trai", Layer = AvatarLayerType.Hat, AssetKey = "hat_cap", PrimaryColorHex = "#1CB0F6", SecondaryColorHex = "#1899D6", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hat_conical_vn", Name = "Nón Lá VinaFlash", Layer = AvatarLayerType.Hat, AssetKey = "hat_conical", PrimaryColorHex = "#F4D03F", SecondaryColorHex = "#D4AC0D", UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = "avatar_conical_hat", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 6. Accessory
            new() { Code = "acc_none", Name = "Không phụ kiện", Layer = AvatarLayerType.Accessory, AssetKey = "none", PrimaryColorHex = "#E5E5E5", SecondaryColorHex = "#AFAFAF", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "acc_glasses_round", Name = "Kính Tròn Tri Thức", Layer = AvatarLayerType.Accessory, AssetKey = "acc_glasses", PrimaryColorHex = "#2C3E50", SecondaryColorHex = "#78D6FF", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "acc_headphones", Name = "Tai Nghe Luyện Nghe", Layer = AvatarLayerType.Accessory, AssetKey = "acc_headphones", PrimaryColorHex = "#CE82FF", SecondaryColorHex = "#A355DB", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 7. Frame
            new() { Code = "frame_none", Name = "Không khung", Layer = AvatarLayerType.Frame, AssetKey = "none", PrimaryColorHex = "#E5E5E5", SecondaryColorHex = "#AFAFAF", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "frame_green_leaf", Name = "Khung Lá Xanh", Layer = AvatarLayerType.Frame, AssetKey = "frame_leaf", PrimaryColorHex = "#58CC02", SecondaryColorHex = "#58A700", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "frame_golden_lotus", Name = "Khung Sen Vàng", Layer = AvatarLayerType.Frame, AssetKey = "frame_gold", PrimaryColorHex = "#FFC800", SecondaryColorHex = "#FF9600", UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = "frame_golden_lotus", SortOrder = 3, CreatedAt = now, UpdatedAt = now }
        };

        var existingPartCodes = (await db.AvatarParts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(p => p.Code)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var p in parts)
        {
            if (!existingPartCodes.Contains(p.Code))
            {
                db.AvatarParts.Add(p);
            }
        }

        var titles = new ProfileTitle[]
        {
            new() { Code = "title_learner", Name = "Học Viên Mới", Description = "Danh hiệu mặc định khi bắt đầu hành trình học tiếng Anh.", IsDefault = true, SortOrder = 1, CreatedAt = now, UpdatedAt = now },
            new() { Code = "title_explorer", Name = "Nhà Thám Hiểm Ngôn Ngữ", Description = "Dành cho người học yêu thích khám phá từ vựng mỗi ngày.", SortOrder = 2, CreatedAt = now, UpdatedAt = now },
            new() { Code = "title_diligent_bee", Name = "Ong Chăm Chỉ", Description = "Mở khóa tại Cửa hàng VinaFlash.", UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = "title_diligent_bee", SortOrder = 3, CreatedAt = now, UpdatedAt = now }
        };

        var existingTitleCodes = (await db.ProfileTitles
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Select(t => t.Code)
            .ToListAsync(ct)).ToHashSet(StringComparer.OrdinalIgnoreCase);

        foreach (var t in titles)
        {
            if (!existingTitleCodes.Contains(t.Code))
            {
                db.ProfileTitles.Add(t);
            }
        }

        await db.SaveChangesAsync(ct);
    }
}
