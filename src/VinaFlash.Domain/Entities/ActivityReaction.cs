using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Cảm xúc (tim, chúc mừng, lửa, vỗ tay) của người dùng trên một sự kiện Feed.
/// Ràng buộc Unique (ActivityEventId, UserId): mỗi người có tối đa 1 cảm xúc đang hoạt động trên mỗi sự kiện.
/// </summary>
public sealed class ActivityReaction : BaseEntity
{
    public Guid ActivityEventId { get; set; }
    public Guid UserId { get; set; }
    public ReactionType Reaction { get; set; } = ReactionType.Heart;

    public ActivityEvent? ActivityEvent { get; set; }
}
