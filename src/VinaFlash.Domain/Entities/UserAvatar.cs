using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Trạng thái trang bị Avatar hiện tại của người dùng (1-1 với AppUser).
/// Lưu mã từng lớp (~150 bytes) để client ghép vector thời gian thực 0ms.
/// </summary>
public sealed class UserAvatar : BaseEntity
{
    public Guid UserId { get; set; }

    public string BackgroundCode { get; set; } = "bg_sky";
    public string BodyCode { get; set; } = "body_hoodie_green";
    public string FaceCode { get; set; } = "face_happy";
    public string HairCode { get; set; } = "hair_short_dark";
    public string? HatCode { get; set; }
    public string? AccessoryCode { get; set; }
    public string? FrameCode { get; set; }
}
