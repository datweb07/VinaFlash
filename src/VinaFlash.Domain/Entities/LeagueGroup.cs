using VinaFlash.Domain.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Một bảng đấu khoảng 30 người cùng hạng trong 1 mùa giải tuần.
/// </summary>
public sealed class LeagueGroup : BaseEntity
{
    public Guid LeagueSeasonId { get; set; }
    public LeagueTier Tier { get; set; } = LeagueTier.Bronze;
    public int GroupNumber { get; set; } = 1;
    public int MemberCount { get; set; }

    public LeagueSeason? Season { get; set; }
    public ICollection<LeagueMember> Members { get; set; } = new List<LeagueMember>();
}
