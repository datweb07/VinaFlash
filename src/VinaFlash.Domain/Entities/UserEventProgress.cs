using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Tiến độ và số dư vật phẩm sự kiện của từng người dùng trong một sự kiện theo mùa.
/// Unique Index (UserId, SeasonalEventId).
/// </summary>
public sealed class UserEventProgress : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid SeasonalEventId { get; set; }

    /// <summary>
    /// Tổng vật phẩm sự kiện đã thu thập (dùng để mở khóa bậc thưởng theo mốc).
    /// </summary>
    public int EarnedCurrencyTotal { get; set; }

    /// <summary>
    /// Số dư vật phẩm sự kiện hiện có để đổi quà tại Cửa hàng sự kiện.
    /// </summary>
    public int CurrentCurrencyBalance { get; set; }

    public int LessonsCompletedInEvent { get; set; }
    public int XpEarnedInEvent { get; set; }
    public int PerfectLessonsInEvent { get; set; }
    public int SpeakingCompletedInEvent { get; set; }
    public int PracticeSessionsInEvent { get; set; }

    public string ClaimedTaskCodesJson { get; set; } = "[]";
    public string ClaimedTierOrdersJson { get; set; } = "[]";
    public string PurchasedShopCountsJson { get; set; } = "{}";

    /// <summary>Khóa tương tranh: tăng mỗi lần ghi, ghi đè bản cũ sẽ bị từ chối.</summary>
    public int Version { get; set; }

    public SeasonalEvent? SeasonalEvent { get; set; }
}
