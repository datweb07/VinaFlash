using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

public class UserAchievement : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid AchievementId { get; set; }
    public Achievement? Achievement { get; set; }
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;

    /// <summary>
    /// Bậc cao nhất người dùng đã đạt (với Badge là Bronze, với Medal tăng dần Bronze -> Diamond).
    /// </summary>
    public MedalTier AchievedTier { get; set; } = MedalTier.Bronze;

    /// <summary>
    /// Bậc cao nhất người dùng đã bấm nút "Nhận thưởng" (Claim) để đảm bảo mỗi bậc chỉ nhận thưởng 1 lần.
    /// </summary>
    public MedalTier ClaimedTier { get; set; } = MedalTier.None;

    public bool IsRewardClaimed { get; set; }
    public DateTime? ClaimedAtUtc { get; set; }
}
