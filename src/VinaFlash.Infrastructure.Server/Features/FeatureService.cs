using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Features;

public interface IFeatureService
{
    /// <summary>
    /// Chức năng này có mở cho người này không. Không truyền người thì hỏi "có mở cho tất cả mọi người không".
    /// Chỉ trả lời về công tắc; thiếu khóa hay thiếu cấu hình vẫn do từng dịch vụ tự kiểm như trước.
    /// </summary>
    Task<bool> IsOnAsync(string code, Guid? userId, CancellationToken ct = default);

    /// <summary>Có đang bật cho ít nhất một nhóm người không.</summary>
    Task<bool> IsOnForAnyoneAsync(string code, CancellationToken ct = default);

    /// <summary>Trang Tính năng đã từng lưu công tắc này chưa. Chưa thì giữ nguyên cách trả lời của phiên bản trước.</summary>
    Task<bool> IsManagedAsync(string code, CancellationToken ct = default);

    /// <summary>Bỏ hẹn giờ khi trang khác vừa đổi trực tiếp khóa cũ.</summary>
    Task ForgetScheduleAsync(string code, CancellationToken ct = default);
}

public sealed class FeatureService : IFeatureService
{
    public const string ErrorCode = "FEATURE_OFF";

    private readonly AppDbContext _db;
    private readonly SettingsSnapshot _settings;
    private readonly IDateTimeProvider _clock;

    public FeatureService(AppDbContext db, SettingsSnapshot settings, IDateTimeProvider clock) => (_db, _settings, _clock) = (db, settings, clock);

    public static string OffMessage(string code) => FeatureCatalog.Find(code)!.OffMessage;

    public async Task<bool> IsOnAsync(string code, Guid? userId, CancellationToken ct = default)
    {
        var feature = FeatureCatalog.Find(code) ?? throw new ArgumentException($"Không có chức năng '{code}'.", nameof(code));
        var settings = await _settings.LoadAsync(ct);
        if (code is FeatureCodes.AiTutor or FeatureCodes.AiExplain && IsAiStopped(settings)) return false;
        var rule = Read(feature, settings);
        if (!rule.IsOnAt(_clock.UtcNow)) return false;
        if (!feature.PerPerson || rule.Audience == FeatureAudience.All) return true;
        if (userId is not { } user) return false;
        return rule.Audience switch
        {
            FeatureAudience.People => rule.UserIds.Contains(user),
            FeatureAudience.Percent => FeatureRule.IsInPercent(code, user, rule.Percent),
            _ => await _db.UserRoles.AnyAsync(ur => ur.UserId == user && _db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Admin), ct)
        };
    }

    public async Task<bool> IsOnForAnyoneAsync(string code, CancellationToken ct = default) =>
        Read(FeatureCatalog.Find(code)!, await _settings.LoadAsync(ct)).IsOnAt(_clock.UtcNow);

    public async Task<bool> IsManagedAsync(string code, CancellationToken ct = default) =>
        (await _settings.LoadAsync(ct)).ContainsKey(FeatureCatalog.Find(code)!.RuleKey);

    public async Task ForgetScheduleAsync(string code, CancellationToken ct = default)
    {
        var feature = FeatureCatalog.Find(code)!;
        var row = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == feature.RuleKey, ct);
        if (row is null || FeatureRule.Parse(row.ValueJson) is not { } rule || rule is { OnAtUtc: null, OffAtUtc: null }) return;
        row.ValueJson = JsonSerializer.Serialize(rule with { OnAtUtc = null, OffAtUtc = null });
        row.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
    }

    public static bool IsAiStopped(IReadOnlyDictionary<string, string> settings) =>
        SettingsSnapshot.ReadBool(settings.GetValueOrDefault(AiTutorPolicyAndGuardEngine.EmergencyDisabledKey)) == true;

    /// <summary>
    /// Ghép khóa cũ (đang bật hay tắt) với khóa của trang Tính năng (ai được dùng, hẹn giờ).
    /// Giá trị hỏng thì dùng mặc định, không báo lỗi cho người học; trang Tình trạng sẽ chỉ ra.
    /// </summary>
    public static FeatureRule Read(FeatureDefinition feature, IReadOnlyDictionary<string, string> settings)
    {
        var rule = settings.TryGetValue(feature.RuleKey, out var json) ? FeatureRule.Parse(json) : null;
        rule ??= new FeatureRule { On = feature.DefaultOn };
        return feature.Existing is { } existing ? rule with { On = ReadExisting(existing, settings.GetValueOrDefault(existing.Key)) ?? feature.DefaultOn } : rule;
    }

    private static bool? ReadExisting(ExistingSwitch existing, string? json)
    {
        if (existing.Property is null) return SettingsSnapshot.ReadBool(json);
        if (SettingsSnapshot.ReadJson(json) is not { ValueKind: JsonValueKind.Object } value) return null;
        foreach (var property in value.EnumerateObject())
        {
            if (property.Name.Equals(existing.Property, StringComparison.OrdinalIgnoreCase)) return SettingsSnapshot.ReadBool(property.Value.GetRawText());
        }
        return null;
    }

    /// <summary>Chỉ đổi đúng một trường, giữ nguyên các số khác người quản trị đã đặt.</summary>
    public static string WriteExisting(ExistingSwitch existing, string? json, bool on)
    {
        if (existing.Property is null) return on ? "true" : "false";
        JsonObject value;
        try
        {
            value = string.IsNullOrWhiteSpace(json) ? [] : JsonNode.Parse(json) as JsonObject ?? [];
        }
        catch (JsonException)
        {
            value = [];
        }
        string name = value.Select(p => p.Key).FirstOrDefault(k => k.Equals(existing.Property, StringComparison.OrdinalIgnoreCase)) ?? existing.Property;
        value[name] = on;
        return value.ToJsonString();
    }

    /// <summary>Dấu của giá trị đang lưu. Người lưu sau gửi dấu cũ thì bị từ chối thay vì ghi đè.</summary>
    public static string Revision(FeatureDefinition feature, string? ruleJson, string? existingJson)
    {
        bool? on = feature.Existing is { } existing ? ReadExisting(existing, existingJson) : null;
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes($"{ruleJson}|{on}")))[..16];
    }
}
