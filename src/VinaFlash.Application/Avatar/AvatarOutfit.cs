using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Avatar;

/// <summary>Mặc một món lên nhân vật mà không đụng tới các món khác.</summary>
public static class AvatarOutfit
{
    /// <summary>Mã món cho biết nó thuộc lớp nào: "hat_…", "frame_…"</summary>
    public static AvatarConfigDto Wear(AvatarConfigDto avatar, string partCode) => partCode.Split('_')[0] switch
    {
        "hat" => avatar with { HatCode = partCode },
        "frame" => avatar with { FrameCode = partCode },
        "acc" => avatar with { AccessoryCode = partCode },
        "hair" => avatar with { HairCode = partCode },
        "body" => avatar with { BodyCode = partCode },
        "face" => avatar with { FaceCode = partCode },
        "bg" => avatar with { BackgroundCode = partCode },
        _ => avatar
    };

    /// <summary>Mã món trong tủ đồ ứng với vật phẩm vừa mua hoặc vừa nhận; null nếu đó không phải trang phục đã mở.</summary>
    public static string? PartOf(AvatarWardrobeDto wardrobe, string itemCode) =>
        wardrobe.Parts.FirstOrDefault(p => p.IsUnlocked && (p.Code == itemCode || p.ShopItemCode == itemCode))?.Code;

    public static UpdateAvatarRequest ToRequest(AvatarConfigDto a) =>
        new(a.BackgroundCode, a.BodyCode, a.FaceCode, a.HairCode, a.HatCode, a.AccessoryCode, a.FrameCode);
}
