using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Quà tặng gửi giữa hai người bạn.
/// Chống gửi lặp bằng IdempotencyKey (unique) + giới hạn ngày + không tặng Kim cương.
/// </summary>
public sealed class FriendGift : BaseEntity
{
    public Guid SenderUserId { get; set; }
    public Guid ReceiverUserId { get; set; }
    public string GiftCode { get; set; } = string.Empty;
    public string GiftName { get; set; } = string.Empty;
    public GiftRewardKind RewardKind { get; set; } = GiftRewardKind.Coins;
    public int RewardAmount { get; set; }
    public string PresetMessageCode { get; set; } = "msg_keep_going";
    public GiftStatus Status { get; set; } = GiftStatus.Pending;
    public string IdempotencyKey { get; set; } = string.Empty;
    public DateTime ExpiresAtUtc { get; set; }
    public DateTime? OpenedAtUtc { get; set; }
}
