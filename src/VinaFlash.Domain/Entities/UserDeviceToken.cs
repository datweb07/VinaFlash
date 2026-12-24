using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Token thiết bị nhận thông báo đẩy (FCM). Hủy kích hoạt ngay khi người dùng đăng xuất.
/// Tuyệt đối không ghi log giá trị Token.
/// </summary>
public sealed class UserDeviceToken : BaseEntity
{
    public Guid UserId { get; set; }
    public string Token { get; set; } = string.Empty;
    public DevicePlatform Platform { get; set; } = DevicePlatform.Android;
    public string? DeviceName { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime LastRegisteredAtUtc { get; set; } = DateTime.UtcNow;
}
