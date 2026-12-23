using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Chuỗi học chung (Friend Streak) giữa cặp bạn bè UserAId &lt; UserBId.
/// Lưu ngày học theo múi giờ địa phương riêng của từng người để công bằng khi hai người ở khác múi giờ.
/// </summary>
public sealed class FriendStreak : BaseEntity
{
    public Guid UserAId { get; set; }
    public Guid UserBId { get; set; }

    public int CurrentStreak { get; set; }
    public int LongestStreak { get; set; }

    public DateOnly? UserALastLocalDate { get; set; }
    public DateOnly? UserBLastLocalDate { get; set; }
    public DateOnly? LastCompletedSharedDate { get; set; }

    public DateTime? LastNudgedByUserAAtUtc { get; set; }
    public DateTime? LastNudgedByUserBAtUtc { get; set; }

    public Guid GetOtherUserId(Guid myUserId) => UserAId == myUserId ? UserBId : UserAId;
}
