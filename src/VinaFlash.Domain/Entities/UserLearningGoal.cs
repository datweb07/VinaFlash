using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Hồ sơ mục tiêu học tập cá nhân hóa của từng người dùng (1-1 theo UserId).
/// </summary>
public sealed class UserLearningGoal : BaseEntity
{
    public Guid UserId { get; set; }
    public LearningGoalType GoalType { get; set; } = LearningGoalType.DailyCommunication;
    public CefrLevel CurrentEstimatedCefr { get; set; } = CefrLevel.A1;
    public CefrLevel TargetCefr { get; set; } = CefrLevel.B1;
    public int DailyMinutesTarget { get; set; } = 15;
    public DateTime? LastPlacementTestAtUtc { get; set; }
}
