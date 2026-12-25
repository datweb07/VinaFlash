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
            new() { Code = "frame_golden_lotus", Name = "Khung Sen Vàng", Layer = AvatarLayerType.Frame, AssetKey = "frame_gold", PrimaryColorHex = "#FFC800", SecondaryColorHex = "#FF9600", UnlockSource = AvatarUnlockSource.Shop, ShopItemCode = "frame_golden_lotus", SortOrder = 3, CreatedAt = now, UpdatedAt = now },

            // 8. Món miễn phí thêm sau: màu da, kiểu tóc, áo. Mã theo quy ước của AvatarArt
            new() { Code = "bg_night", Name = "Đêm Trăng", Layer = AvatarLayerType.Background, AssetKey = "bg_night", PrimaryColorHex = "#3A4A7A", SecondaryColorHex = "#FFE27A", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "bg_lavender", Name = "Oải Hương", Layer = AvatarLayerType.Background, AssetKey = "bg_lavender", PrimaryColorHex = "#E8D6FF", SecondaryColorHex = "#C9A6F5", SortOrder = 11, CreatedAt = now, UpdatedAt = now },
            new() { Code = "bg_peach", Name = "Đào Phai", Layer = AvatarLayerType.Background, AssetKey = "bg_peach", PrimaryColorHex = "#FFD5CC", SecondaryColorHex = "#FFAB9B", SortOrder = 12, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_aodai_red", Name = "Áo Dài Đỏ", Layer = AvatarLayerType.Body, AssetKey = "body_aodai_red", PrimaryColorHex = "#FF5A5A", SecondaryColorHex = "#FFE27A", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_aodai_purple", Name = "Áo Dài Tím", Layer = AvatarLayerType.Body, AssetKey = "body_aodai_purple", PrimaryColorHex = "#A560E8", SecondaryColorHex = "#EBD3FF", SortOrder = 11, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_overalls_denim", Name = "Yếm Bò", Layer = AvatarLayerType.Body, AssetKey = "body_overalls_denim", PrimaryColorHex = "#4C7FB8", SecondaryColorHex = "#FFC800", SortOrder = 12, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_stripe_red", Name = "Áo Kẻ Đỏ", Layer = AvatarLayerType.Body, AssetKey = "body_stripe_red", PrimaryColorHex = "#FF5A5A", SecondaryColorHex = "#FFE27A", SortOrder = 13, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_stripe_blue", Name = "Áo Kẻ Lam", Layer = AvatarLayerType.Body, AssetKey = "body_stripe_blue", PrimaryColorHex = "#1CB0F6", SecondaryColorHex = "#DDF4FF", SortOrder = 14, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_hoodie_purple", Name = "Hoodie Tím", Layer = AvatarLayerType.Body, AssetKey = "body_hoodie_purple", PrimaryColorHex = "#A560E8", SecondaryColorHex = "#EBD3FF", SortOrder = 15, CreatedAt = now, UpdatedAt = now },
            new() { Code = "body_sweater_brown", Name = "Áo Len Nâu", Layer = AvatarLayerType.Body, AssetKey = "body_sweater_brown", PrimaryColorHex = "#9A6A4C", SecondaryColorHex = "#F0D9C4", SortOrder = 16, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_happy_honey", Name = "Cười Tươi, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_happy_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_happy_tan", Name = "Cười Tươi, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_happy_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 11, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_happy_deep", Name = "Cười Tươi, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_happy_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 12, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wink_honey", Name = "Nháy Mắt, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_wink_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 13, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wink_tan", Name = "Nháy Mắt, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_wink_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 14, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wink_deep", Name = "Nháy Mắt, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_wink_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 15, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_focused_honey", Name = "Tập Trung, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_focused_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 16, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_focused_tan", Name = "Tập Trung, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_focused_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 17, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_focused_deep", Name = "Tập Trung, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_focused_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 18, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_grin_fair", Name = "Cười Tít Mắt, da sáng", Layer = AvatarLayerType.Face, AssetKey = "face_grin_fair", PrimaryColorHex = "#FFDDBF", SecondaryColorHex = "#F2BE98", SortOrder = 19, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_grin_honey", Name = "Cười Tít Mắt, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_grin_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 20, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_grin_tan", Name = "Cười Tít Mắt, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_grin_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 21, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_grin_deep", Name = "Cười Tít Mắt, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_grin_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 22, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_calm_fair", Name = "Bình Yên, da sáng", Layer = AvatarLayerType.Face, AssetKey = "face_calm_fair", PrimaryColorHex = "#FFDDBF", SecondaryColorHex = "#F2BE98", SortOrder = 23, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_calm_honey", Name = "Bình Yên, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_calm_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 24, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_calm_tan", Name = "Bình Yên, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_calm_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 25, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_calm_deep", Name = "Bình Yên, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_calm_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 26, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wow_fair", Name = "Ngạc Nhiên, da sáng", Layer = AvatarLayerType.Face, AssetKey = "face_wow_fair", PrimaryColorHex = "#FFDDBF", SecondaryColorHex = "#F2BE98", SortOrder = 27, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wow_honey", Name = "Ngạc Nhiên, da mật ong", Layer = AvatarLayerType.Face, AssetKey = "face_wow_honey", PrimaryColorHex = "#F5C396", SecondaryColorHex = "#DFA070", SortOrder = 28, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wow_tan", Name = "Ngạc Nhiên, da nâu", Layer = AvatarLayerType.Face, AssetKey = "face_wow_tan", PrimaryColorHex = "#D99C6A", SecondaryColorHex = "#BC7C4C", SortOrder = 29, CreatedAt = now, UpdatedAt = now },
            new() { Code = "face_wow_deep", Name = "Ngạc Nhiên, da sẫm", Layer = AvatarLayerType.Face, AssetKey = "face_wow_deep", PrimaryColorHex = "#8E5A3A", SecondaryColorHex = "#6F4229", SortOrder = 30, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_short_brown", Name = "Tóc Ngắn Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_short_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_short_gold", Name = "Tóc Ngắn Vàng", Layer = AvatarLayerType.Hair, AssetKey = "hair_short_gold", PrimaryColorHex = "#E8A93A", SecondaryColorHex = "#C4821C", SortOrder = 11, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bob_dark", Name = "Tóc Bob Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_bob_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 12, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bob_pink", Name = "Tóc Bob Hồng", Layer = AvatarLayerType.Hair, AssetKey = "hair_bob_pink", PrimaryColorHex = "#F27BA5", SecondaryColorHex = "#D05583", SortOrder = 13, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_spiky_dark", Name = "Tóc Dựng Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_spiky_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 14, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_spiky_brown", Name = "Tóc Dựng Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_spiky_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 15, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_spiky_gold", Name = "Tóc Dựng Vàng", Layer = AvatarLayerType.Hair, AssetKey = "hair_spiky_gold", PrimaryColorHex = "#E8A93A", SecondaryColorHex = "#C4821C", SortOrder = 16, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_long_dark", Name = "Tóc Dài Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_long_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 17, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_long_brown", Name = "Tóc Dài Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_long_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 18, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_long_pink", Name = "Tóc Dài Hồng", Layer = AvatarLayerType.Hair, AssetKey = "hair_long_pink", PrimaryColorHex = "#F27BA5", SecondaryColorHex = "#D05583", SortOrder = 19, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_curly_dark", Name = "Tóc Xoăn Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_curly_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 20, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_curly_brown", Name = "Tóc Xoăn Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_curly_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 21, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_curly_indigo", Name = "Tóc Xoăn Chàm", Layer = AvatarLayerType.Hair, AssetKey = "hair_curly_indigo", PrimaryColorHex = "#5A4B96", SecondaryColorHex = "#40346F", SortOrder = 22, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bun_dark", Name = "Tóc Búi Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_bun_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 23, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bun_brown", Name = "Tóc Búi Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_bun_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 24, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_bun_gold", Name = "Tóc Búi Vàng", Layer = AvatarLayerType.Hair, AssetKey = "hair_bun_gold", PrimaryColorHex = "#E8A93A", SecondaryColorHex = "#C4821C", SortOrder = 25, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_side_dark", Name = "Tóc Rẽ Ngôi Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_side_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 26, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_side_brown", Name = "Tóc Rẽ Ngôi Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_side_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 27, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_side_indigo", Name = "Tóc Rẽ Ngôi Chàm", Layer = AvatarLayerType.Hair, AssetKey = "hair_side_indigo", PrimaryColorHex = "#5A4B96", SecondaryColorHex = "#40346F", SortOrder = 28, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_pony_dark", Name = "Tóc Đuôi Ngựa Đen", Layer = AvatarLayerType.Hair, AssetKey = "hair_pony_dark", PrimaryColorHex = "#2F3A44", SecondaryColorHex = "#1F2830", SortOrder = 29, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_pony_brown", Name = "Tóc Đuôi Ngựa Nâu", Layer = AvatarLayerType.Hair, AssetKey = "hair_pony_brown", PrimaryColorHex = "#7A4A36", SecondaryColorHex = "#5A3425", SortOrder = 30, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hair_pony_pink", Name = "Tóc Đuôi Ngựa Hồng", Layer = AvatarLayerType.Hair, AssetKey = "hair_pony_pink", PrimaryColorHex = "#F27BA5", SecondaryColorHex = "#D05583", SortOrder = 31, CreatedAt = now, UpdatedAt = now },
            new() { Code = "hat_beanie_red", Name = "Mũ Len Đỏ", Layer = AvatarLayerType.Hat, AssetKey = "hat_beanie_red", PrimaryColorHex = "#FF5A5A", SecondaryColorHex = "#D63A3A", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "acc_scarf_red", Name = "Khăn Quàng Đỏ", Layer = AvatarLayerType.Accessory, AssetKey = "acc_scarf_red", PrimaryColorHex = "#FF5A5A", SecondaryColorHex = "#D63A3A", SortOrder = 10, CreatedAt = now, UpdatedAt = now },
            new() { Code = "acc_sunglasses", Name = "Kính Râm", Layer = AvatarLayerType.Accessory, AssetKey = "acc_sunglasses", PrimaryColorHex = "#33404A", SecondaryColorHex = "#8FA3B0", SortOrder = 11, CreatedAt = now, UpdatedAt = now }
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
