using System.Text;
using System.Text.Json;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Feed;

/// <summary>
/// Động cơ render mẫu câu cố định, gộp sự kiện trùng, lọc quyền riêng tư và mã hóa con trỏ phân trang cho Feed.
/// 100% thuần Application (0 dependency DB/UI) để tái sử dụng và unit test triệt để.
/// </summary>
public static class FeedTemplateAndCursorEngine
{
    public static readonly TimeSpan FoldingWindow = TimeSpan.FromHours(6);

    public sealed record RawFeedCandidate(
        Guid EventId,
        Guid ActorUserId,
        ActivityEventType EventType,
        string PayloadJson,
        DateTime CreatedAtUtc);

    public sealed record FoldedFeedCandidate(
        RawFeedCandidate Primary,
        int AggregatedCount, int OtherActors = 0);

    /// <summary>
    /// Kiểm tra quyền xem 1 sự kiện Feed:
    /// - Chặn 2 chiều -> luôn ẩn.
    /// - Chính chủ luôn thấy sự kiện của mình.
    /// - Người khác chỉ thấy khi chủ sự kiện bật ShowActivityOnFeed và Visibility cho phép.
    /// </summary>
    public static bool CanViewFeedEvent(
        Guid viewerId,
        Guid actorUserId,
        ProfileVisibility eventVisibility,
        bool actorAllowsFeed,
        bool isFriend,
        bool isBlockedEitherWay)
    {
        if (isBlockedEitherWay) return false;
        if (viewerId == actorUserId) return true;
        if (!actorAllowsFeed) return false;

        return eventVisibility switch
        {
            ProfileVisibility.Public => true,
            ProfileVisibility.FriendsOnly => isFriend,
            ProfileVisibility.Private => false,
            _ => false
        };
    }

    /// <summary>
    /// Sinh câu trạng thái cố định từ mẫu (template) tiếng Việt - không bao giờ hiển thị văn bản tự do do user nhập.
    /// </summary>
    public static (string Headline, string? Detail) RenderMessage(
        string actorDisplayName,
        ActivityEventType eventType,
        string? payloadJson,
        int aggregatedCount = 1,
        int otherActors = 0)
    {
        string actor = string.IsNullOrWhiteSpace(actorDisplayName) ? "Học viên" : actorDisplayName.Trim();
        var props = ParsePayload(payloadJson);

        string title = GetString(props, "title") ?? GetString(props, "questTitle") ?? "Thành tích mới";
        string unitTitle = GetString(props, "unitTitle") ?? "một chương học";
        string leagueName = GetString(props, "leagueName") ?? "hạng mới";
        int streakDays = GetInt(props, "streakDays") ?? GetInt(props, "streak") ?? 7;
        string tierLabel = FormatTierVi(GetString(props, "tier"));

        if (otherActors > 0)
        {
            string people = $"{actor} và {otherActors} người khác";
            return eventType switch
            {
                ActivityEventType.LeaguePromoted => ($"{people} đã lên hạng {leagueName}! 🏆", null),
                ActivityEventType.StreakMilestone => ($"{people} đạt chuỗi học {streakDays} ngày! 🔥", null),
                _ => ($"{people} đã hoàn thành {unitTitle}!", null)
            };
        }

        if (aggregatedCount > 1)
        {
            return eventType switch
            {
                ActivityEventType.BadgeUnlocked => (
                    $"{actor} vừa nhận {aggregatedCount} huy hiệu mới!",
                    $"Gần nhất: \"{title}\""),
                ActivityEventType.QuestCompleted => (
                    $"{actor} vừa hoàn thành {aggregatedCount} nhiệm vụ!",
                    $"Gần nhất: \"{title}\""),
                ActivityEventType.UnitCompleted => (
                    $"{actor} vừa hoàn thành {aggregatedCount} chương học!",
                    $"Gần nhất: {unitTitle}"),
                _ => RenderSingle(actor, eventType, title, tierLabel, streakDays, unitTitle, leagueName)
            };
        }

        return RenderSingle(actor, eventType, title, tierLabel, streakDays, unitTitle, leagueName);
    }

    private static (string Headline, string? Detail) RenderSingle(
        string actor,
        ActivityEventType eventType,
        string title,
        string tierLabel,
        int streakDays,
        string unitTitle,
        string leagueName) => eventType switch
    {
        ActivityEventType.BadgeUnlocked => (
            $"{actor} vừa nhận huy hiệu \"{title}\"!",
            "Chúc mừng thành tích mới trên hành trình chinh phục tiếng Anh."),
        ActivityEventType.MedalTierUp => (
            $"{actor} vừa thăng bậc {tierLabel} cho huân chương \"{title}\"!",
            "Kiên trì mỗi ngày để tiến tới bậc Kim cương."),
        ActivityEventType.StreakMilestone => (
            $"{actor} đạt chuỗi học {streakDays} ngày liên tiếp! 🔥",
            "Giữ vững phong độ học tiếng Anh không ngắt quãng."),
        ActivityEventType.UnitCompleted => (
            $"{actor} vừa hoàn thành {unitTitle}!",
            "Thêm một cột mốc vững chắc trên lộ trình."),
        ActivityEventType.LeaguePromoted => (
            $"{actor} vừa lên hạng {leagueName}! 🏆",
            "Thăng hạng xuất sắc tại giải đấu tuần."),
        ActivityEventType.QuestCompleted => (
            $"{actor} vừa hoàn thành nhiệm vụ \"{title}\"!",
            "Đã nhận thưởng nhiệm vụ thành công."),
        _ => (
            $"{actor} vừa đạt một cột mốc học tập mới!",
            null)
    };

    /// <summary>
    /// Gộp các sự kiện lặp lại của cùng 1 người dùng và cùng loại trong khoảng thời gian FoldingWindow (6 giờ)
    /// để tránh spam Feed (ví dụ hoàn thành liên tiếp 4 nhiệm vụ -> gộp thành 1 thẻ).
    /// Giả định đầu vào đã sắp xếp giảm dần theo CreatedAtUtc.
    /// </summary>
    public static IReadOnlyList<FoldedFeedCandidate> FoldConsecutiveEvents(
        IReadOnlyList<RawFeedCandidate> descendingEvents)
    {
        if (descendingEvents.Count == 0) return Array.Empty<FoldedFeedCandidate>();

        var result = new List<FoldedFeedCandidate>(descendingEvents.Count);
        var groupActors = new HashSet<Guid>();
        foreach (var ev in descendingEvents)
        {
            // Nhiều người cùng đạt một mốc liền nhau: "Lan và 2 người khác đã lên Hạng Bạc".
            // Chỉ gộp các sự kiện LIỀN KỀ để con trỏ phân trang không bỏ sót.
            if (result.Count > 0 && SharedSubject(ev) is { } subject)
            {
                var group = result[^1];
                bool sameMoment = group.Primary.EventType == ev.EventType &&
                                  SharedSubject(group.Primary) == subject &&
                                  (group.Primary.CreatedAtUtc - ev.CreatedAtUtc).Duration() <= CrossActorWindow;

                if (sameMoment && (!groupActors.Contains(ev.ActorUserId) || group.OtherActors > 0))
                {
                    groupActors.Add(ev.ActorUserId);
                    result[^1] = group with { AggregatedCount = group.AggregatedCount + 1, OtherActors = groupActors.Count - 1 };
                    continue;
                }
            }

            if (result.Count > 0 && IsFoldableType(ev.EventType))
            {
                var prev = result[^1];
                bool sameActorAndType = prev.OtherActors == 0 && prev.Primary.ActorUserId == ev.ActorUserId &&
                                        prev.Primary.EventType == ev.EventType;
                bool withinWindow = (prev.Primary.CreatedAtUtc - ev.CreatedAtUtc).Duration() <= FoldingWindow;

                if (sameActorAndType && withinWindow)
                {
                    result[^1] = prev with { AggregatedCount = prev.AggregatedCount + 1 };
                    continue;
                }
            }

            result.Add(new FoldedFeedCandidate(ev, 1));
            groupActors.Clear();
            groupActors.Add(ev.ActorUserId);
        }

        return result;
    }

    /// <summary>
    /// Mã hóa con trỏ phân trang (Keyset pagination) ổn định theo (CreatedAtUtc, EventId).
    /// </summary>
    public static string EncodeCursor(DateTime createdAtUtc, Guid eventId)
    {
        var normalizedUtc = createdAtUtc.Kind == DateTimeKind.Local
            ? createdAtUtc.ToUniversalTime()
            : DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc);
        string raw = $"{normalizedUtc.Ticks}:{eventId:N}";
        return Convert.ToBase64String(Encoding.UTF8.GetBytes(raw))
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
    }

    public static bool TryDecodeCursor(string? cursor, out DateTime createdAtUtc, out Guid eventId)
    {
        createdAtUtc = default;
        eventId = default;

        if (string.IsNullOrWhiteSpace(cursor)) return false;

        try
        {
            string padded = cursor.Trim().Replace('-', '+').Replace('_', '/');
            int mod = padded.Length % 4;
            if (mod == 2) padded += "==";
            else if (mod == 3) padded += "=";
            else if (mod == 1) return false;

            string decoded = Encoding.UTF8.GetString(Convert.FromBase64String(padded));
            var parts = decoded.Split(':');
            if (parts.Length != 2) return false;

            if (!long.TryParse(parts[0], out long ticks) || ticks <= 0) return false;
            if (!Guid.TryParseExact(parts[1], "N", out eventId)) return false;

            createdAtUtc = new DateTime(ticks, DateTimeKind.Utc);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static readonly TimeSpan CrossActorWindow = TimeSpan.FromHours(24);

    /// <summary>Mốc mà nhiều người có thể cùng đạt; null nếu loại sự kiện không gộp giữa nhiều người.</summary>
    private static string? SharedSubject(RawFeedCandidate ev)
    {
        var props = ParsePayload(ev.PayloadJson);
        return ev.EventType switch
        {
            ActivityEventType.LeaguePromoted => GetString(props, "leagueName"),
            ActivityEventType.StreakMilestone => (GetInt(props, "streakDays") ?? GetInt(props, "streak"))?.ToString(),
            ActivityEventType.UnitCompleted => GetString(props, "unitTitle"),
            _ => null
        };
    }

    private static bool IsFoldableType(ActivityEventType type) => type is
        ActivityEventType.QuestCompleted or
        ActivityEventType.BadgeUnlocked or
        ActivityEventType.UnitCompleted;

    private static string FormatTierVi(string? tierRaw) => tierRaw?.Trim().ToLowerInvariant() switch
    {
        "bronze" or "1" => "Đồng",
        "silver" or "2" => "Bạc",
        "gold" or "3" => "Vàng",
        "diamond" or "4" => "Kim cương",
        _ => "mới"
    };

    private static Dictionary<string, JsonElement> ParsePayload(string? json)
    {
        var dict = new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) return dict;

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var prop in doc.RootElement.EnumerateObject())
                {
                    dict[prop.Name] = prop.Value.Clone();
                }
            }
        }
        catch
        {
            // Bỏ qua JSON lỗi, fallback sang mẫu mặc định an toàn
        }

        return dict;
    }

    private static string? GetString(Dictionary<string, JsonElement> props, string key)
    {
        if (!props.TryGetValue(key, out var el)) return null;
        string? value = el.ValueKind == JsonValueKind.String ? el.GetString() : el.ToString();
        if (string.IsNullOrWhiteSpace(value)) return null;
        string cleaned = value.Trim();
        return cleaned.Length > 100 ? cleaned[..100] : cleaned;
    }

    private static int? GetInt(Dictionary<string, JsonElement> props, string key)
    {
        if (!props.TryGetValue(key, out var el)) return null;
        if (el.ValueKind == JsonValueKind.Number && el.TryGetInt32(out int num)) return num;
        if (el.ValueKind == JsonValueKind.String && int.TryParse(el.GetString(), out int parsed)) return parsed;
        return null;
    }
}
