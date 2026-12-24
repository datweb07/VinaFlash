using VinaFlash.Domain.Common;

namespace VinaFlash.Domain.Entities;

/// <summary>
/// Sổ nhận thưởng và đổi quà sự kiện. Chỉ mục duy nhất (UserId, SeasonalEventId, Kind, RefKey)
/// bảo đảm một phần thưởng chỉ trao một lần; gửi lại thì trả đúng ResponseJson cũ.
/// </summary>
public sealed class EventClaim : BaseEntity
{
    public Guid UserId { get; set; }
    public Guid SeasonalEventId { get; set; }
    public string Kind { get; set; } = string.Empty;
    public string RefKey { get; set; } = string.Empty;
    public string ResponseJson { get; set; } = "{}";
}
