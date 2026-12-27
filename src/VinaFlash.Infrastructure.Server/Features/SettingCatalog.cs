using System.Text.Json;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Energy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Plans;
using VinaFlash.Application.Speaking;
using VinaFlash.Infrastructure.Server.Releases;

namespace VinaFlash.Infrastructure.Server.Features;

/// <param name="Editable">Sửa được qua trang Cài đặt. Khóa khác có trang riêng hoặc do hệ thống tự ghi.</param>
public sealed record SettingDefinition(string Key, bool Editable, Func<JsonElement, bool> IsValid);

/// <summary>Khóa nào được sửa, kiểu và khoảng giá trị ra sao. Trước đây trang Cài đặt ghi được khóa bất kỳ với giá trị bất kỳ.</summary>
public static class SettingCatalog
{
    public const string WebBannerKey = "web.banner";

    public static readonly IReadOnlyList<SettingDefinition> All =
    [
        new("dailyXpCapPerLesson", true, v => IsInt(v, 1, 1000)),
        new("dailyGoalOptions", true, IsGoalList),
        new("heartsEnabled", true, IsBool),
        new(WebBannerKey, true, WebBanner.IsValid),
        new(AiTutorPolicyAndGuardEngine.DailyTurnLimitKey, true, v => IsInt(v, 1, 100)),
        new(AiTutorPolicyAndGuardEngine.DailyGlobalCostCapUsdKey, true, v => ReadNumber(v) is > 0 and <= 1000),
        new(EconomyFormulaSettings.AppSettingKey, true, IsFormula),

        new(AiTutorPolicyAndGuardEngine.FeatureFlagEnabledKey, false, IsBool),
        new(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey, false, IsBool),
        new(NotificationPolicyEngine.FcmFeatureFlagKey, false, IsBool),
        new(EnergyRules.SettingKey, false, Reads<EnergyRules>),
        new(PlanRules.SettingKey, false, Reads<PlanRules>),
        new(SpeakingFeatureSettings.AppSettingKey, false, Reads<SpeakingFeatureSettings>),
        new(ReleaseSettings.SettingKey, false, Reads<ReleaseSettings>),
        new(ReleaseSync.SettingKey, false, Reads<ReleaseSync>)
    ];

    public static SettingDefinition? Find(string key) => All.FirstOrDefault(s => s.Key == key);

    /// <summary>Dấu mốc dữ liệu mẫu: sửa tay là máy chủ chèn lại dữ liệu hoặc bỏ qua bước nâng cấp.</summary>
    public static bool IsInternal(string key) => key.StartsWith("system.", StringComparison.Ordinal) || key.StartsWith("events.content.", StringComparison.Ordinal);

    public static bool IsBroken(SettingDefinition setting, string json) => SettingsSnapshot.ReadJson(json) is not { } value || !setting.IsValid(value);

    private static readonly JsonSerializerOptions Loose = new() { PropertyNameCaseInsensitive = true };

    // Bản cũ có thể đã lưu "true" hay "20" trong dấu nháy và phần đọc vẫn hiểu, nên không coi là hỏng
    private static bool IsBool(JsonElement value) => SettingsSnapshot.ReadBool(value.GetRawText()) is not null;
    private static decimal? ReadNumber(JsonElement value) => decimal.TryParse(value.GetRawText().Trim('"'), System.Globalization.NumberStyles.Number,
        System.Globalization.CultureInfo.InvariantCulture, out decimal number) ? number : null;
    private static bool IsInt(JsonElement value, int min, int max) => ReadNumber(value) is { } number && number == Math.Truncate(number) && number >= min && number <= max;

    private static bool IsGoalList(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() is < 2 or > 6) return false;
        int last = 4;
        foreach (var item in value.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Number || !item.TryGetInt32(out int goal) || goal <= last || goal > 500) return false;
            last = goal;
        }
        return true;
    }

    /// <summary>Trần nhỏ hơn 10 xu một ngày thì phần đọc tự kéo lên 10, nên không cho lưu số mà app sẽ không dùng.</summary>
    private static bool IsFormula(JsonElement value) => Reads<EconomyFormulaSettings>(value)
        && value.EnumerateObject().All(p => p.Value.TryGetInt32(out int number) && number is >= 0 and <= 10_000)
        && value.Deserialize<EconomyFormulaSettings>(Loose)!.DailyCoinEarnCap >= 10;

    private static bool Reads<T>(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return false;
        try
        {
            return value.Deserialize<T>(Loose) is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }
}

/// <summary>Dải tin trên đầu trang web công khai. App không đọc.</summary>
public sealed record WebBanner(bool On, string TextVi, string TextEn, string? Link = null, DateTime? StartsAtUtc = null, DateTime? EndsAtUtc = null)
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static bool IsValid(JsonElement value) => Read(value) is { } banner
        && banner.TextVi is { Length: <= 200 } && banner.TextEn is { Length: <= 200 }
        && (!banner.On || banner.TextVi.Trim().Length > 0 && banner.TextEn.Trim().Length > 0)
        && (string.IsNullOrEmpty(banner.Link) || SafeLink.IsHttps(banner.Link))
        && (banner.StartsAtUtc is null || banner.EndsAtUtc is null || banner.StartsAtUtc < banner.EndsAtUtc);

    /// <summary>Bản đang phải hiện lúc này, hoặc null.</summary>
    public static WebBanner? Live(string? json, DateTime now)
    {
        if (SettingsSnapshot.ReadJson(json) is not { } value || !IsValid(value) || Read(value) is not { On: true } banner) return null;
        return banner.StartsAtUtc?.ToUniversalTime() > now || banner.EndsAtUtc?.ToUniversalTime() <= now ? null : banner;
    }

    private static WebBanner? Read(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object) return null;
        try
        {
            return value.Deserialize<WebBanner>(Json);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

public static class SafeLink
{
    /// <summary>Link do quản trị viên nhập và hiện cho người khác bấm: chỉ nhận https có tên miền, không kèm tài khoản.</summary>
    public static bool IsHttps(string? link) => link is { Length: > 0 and <= 500 }
        && Uri.TryCreate(link.Trim(), UriKind.Absolute, out var uri)
        && uri.Scheme == Uri.UriSchemeHttps && uri.Host.Contains('.') && uri.UserInfo.Length == 0;
}
