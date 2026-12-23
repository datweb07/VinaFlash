namespace VinaFlash.Domain.Enums;

/// <summary>
/// 7 lớp ghép nhân vật Avatar theo thứ tự vẽ từ dưới lên trên:
/// Nền -> Thân -> Mặt -> Tóc -> Mũ -> Phụ kiện -> Khung.
/// </summary>
public enum AvatarLayerType
{
    Background = 0,
    Body = 1,
    Face = 2,
    Hair = 3,
    Hat = 4,
    Accessory = 5,
    Frame = 6
}

public enum AvatarUnlockSource
{
    FreeDefault = 0,
    Shop = 1,
    Achievement = 2,
    Event = 3
}

/// <summary>
/// Mức riêng tư hồ sơ (mặc định Private theo yêu cầu an toàn người dùng).
/// </summary>
public enum ProfileVisibility
{
    Private = 0,
    FriendsOnly = 1,
    Public = 2
}
