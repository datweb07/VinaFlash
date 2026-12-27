using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace VinaFlash.Infrastructure.Server.Features;

public static class FeatureAudience
{
    public const string All = "all";
    public const string Admins = "admins";
    public const string People = "people";
    public const string Percent = "percent";

    public static bool IsKnown(string? value) => value is All or Admins or People or Percent;
}

/// <summary>Trạng thái một công tắc như đã lưu. Danh sách người lưu mã tài khoản, không lưu email.</summary>
public sealed record FeatureRule
{
    [JsonPropertyName("on")] public bool On { get; init; }
    [JsonPropertyName("audience")] public string Audience { get; init; } = FeatureAudience.All;
    [JsonPropertyName("userIds")] public IReadOnlyList<Guid> UserIds { get; init; } = [];
    [JsonPropertyName("percent")] public int Percent { get; init; } = 100;
    [JsonPropertyName("onAt")] public DateTime? OnAtUtc { get; init; }
    [JsonPropertyName("offAt")] public DateTime? OffAtUtc { get; init; }

    /// <summary>Hẹn giờ tính lúc có người hỏi: mốc đã qua gần đây nhất quyết định, chưa qua mốc nào thì theo công tắc.</summary>
    public bool IsOnAt(DateTime now)
    {
        DateTime? on = OnAtUtc <= now ? OnAtUtc : null, off = OffAtUtc <= now ? OffAtUtc : null;
        if (on is null && off is null) return On;
        return off is null || on > off;
    }

    /// <summary>Đưa kết quả của các mốc đã qua vào công tắc rồi bỏ các mốc đó.</summary>
    public FeatureRule Settle(DateTime now) => this with
    {
        On = IsOnAt(now),
        OnAtUtc = OnAtUtc > now ? OnAtUtc : null,
        OffAtUtc = OffAtUtc > now ? OffAtUtc : null
    };

    /// <summary>Cùng một người luôn rơi vào cùng một phía, kể cả khi máy chủ khởi động lại.</summary>
    public static bool IsInPercent(string code, Guid userId, int percent)
    {
        byte[] hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{code}:{userId:N}"));
        return BitConverter.ToUInt32(hash) % 100 < percent;
    }

    /// <summary>Null khi giá trị đã lưu bị hỏng.</summary>
    public static FeatureRule? Parse(string json)
    {
        try
        {
            var rule = JsonSerializer.Deserialize<FeatureRule>(json);
            if (rule is null || !FeatureAudience.IsKnown(rule.Audience) || rule.UserIds is null || rule.Percent is < 0 or > 100) return null;
            return rule with { OnAtUtc = Utc(rule.OnAtUtc), OffAtUtc = Utc(rule.OffAtUtc) };
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static DateTime? Utc(DateTime? value) => value is { } at ? at.Kind == DateTimeKind.Local ? at.ToUniversalTime() : DateTime.SpecifyKind(at, DateTimeKind.Utc) : null;
}
