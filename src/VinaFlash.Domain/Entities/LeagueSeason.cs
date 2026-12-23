using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Mùa giải đấu hằng tuần (theo tuần ISO, ví dụ "2026-W52").
/// IsFinalized đảm bảo tác vụ chốt tuần (BackgroundService) chạy idempotent, không bao giờ chốt 2 lần.
/// </summary>
public sealed class LeagueSeason : BaseEntity
{
    public string WeekKey { get; set; } = string.Empty;
    public DateTime StartsAtUtc { get; set; }
    public DateTime EndsAtUtc { get; set; }
    public bool IsFinalized { get; set; }
    public DateTime? FinalizedAtUtc { get; set; }

    public ICollection<LeagueGroup> Groups { get; set; } = new List<LeagueGroup>();
}
