using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Quan hệ bạn bè / chặn giữa 2 người dùng.
/// Luôn chuẩn hóa UserAId &lt; UserBId kèm Unique Index (UserAId, UserBId) để không bao giờ tồn tại 2 dòng nghịch đảo.
/// </summary>
public sealed class Friendship : BaseEntity
{
    public Guid UserAId { get; set; }
    public Guid UserBId { get; set; }

    /// <summary>
    /// Người gửi lời mời kết bạn (khi Pending/Accepted).
    /// </summary>
    public Guid RequesterId { get; set; }

    /// <summary>
    /// Người thực hiện chặn (chỉ có giá trị khi Status == Blocked).
    /// </summary>
    public Guid? BlockedByUserId { get; set; }

    public FriendshipStatus Status { get; set; } = FriendshipStatus.Pending;
    public DateTime? AcceptedAtUtc { get; set; }

    public Guid GetOtherUserId(Guid myUserId) => UserAId == myUserId ? UserBId : UserAId;
}
