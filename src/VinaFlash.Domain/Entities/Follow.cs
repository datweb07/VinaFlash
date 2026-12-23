using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Quan hệ theo dõi một chiều (Follower -> Followee). Tự động hủy khi một trong hai người chặn nhau.
/// </summary>
public sealed class Follow : BaseEntity
{
    public Guid FollowerId { get; set; }
    public Guid FolloweeId { get; set; }
}
