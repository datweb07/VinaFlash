using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Hồ sơ tùy biến của người học: Username duy nhất, Mã kết bạn, Danh hiệu,
/// tối đa 3 huy hiệu/huân chương trưng bày và cài đặt quyền riêng tư (mặc định Riêng tư).
/// </summary>
public sealed class UserProfileCustomization : BaseEntity
{
    public const int MaxShowcasedBadges = 3;

    public Guid UserId { get; set; }

    /// <summary>
    /// Username duy nhất dạng chữ thường [a-z0-9_] dùng để tìm bạn (không lộ email).
    /// </summary>
    public string Username { get; set; } = string.Empty;

    /// <summary>
    /// Mã kết bạn 8 ký tự dễ đọc (ví dụ: VF7K-9M2P), duy nhất toàn hệ thống.
    /// </summary>
    public string FriendCode { get; set; } = string.Empty;

    public string? SelectedTitleCode { get; set; }

    /// <summary>
    /// Danh sách tối đa 3 AchievementId (lưu JSON array) mà người dùng chọn trưng bày trên hồ sơ.
    /// </summary>
    public string ShowcasedAchievementIdsJson { get; set; } = "[]";

    public ProfileVisibility Visibility { get; set; } = ProfileVisibility.Private;
    public bool ShowStreakOnProfile { get; set; } = true;
    public bool ShowActivityOnFeed { get; set; } = false;
}
