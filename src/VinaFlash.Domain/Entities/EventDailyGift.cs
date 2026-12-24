using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>Quà theo ngày: học đủ số bài trong ngày thì nhận thêm vật phẩm sự kiện.</summary>
public sealed class EventDailyGift : BaseEntity
{
    public Guid SeasonalEventId { get; set; }
    public int Step { get; set; }
    public int RequiredLessons { get; set; }
    public int CurrencyReward { get; set; }

    public SeasonalEvent? SeasonalEvent { get; set; }
}
