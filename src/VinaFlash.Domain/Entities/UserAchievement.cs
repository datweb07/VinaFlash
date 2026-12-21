using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

public class UserAchievement : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid AchievementId { get; set; }
    public Achievement? Achievement { get; set; }
    public DateTime UnlockedAt { get; set; } = DateTime.UtcNow;
}
