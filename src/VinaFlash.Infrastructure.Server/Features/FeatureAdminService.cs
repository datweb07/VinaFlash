using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Plans;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Payments;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Infrastructure.Server.Features;

public sealed record FeaturePerson(Guid Id, string Email, string DisplayName);

/// <param name="IsOn">Công tắc đang bật hay tắt sau khi tính hẹn giờ.</param>
/// <param name="IsEffective">Người học có dùng được thật không, sau khi tính cả cấu hình máy chủ.</param>
/// <param name="Why">off, scheduled, ended, emergency, missing_config, provider_failing, needs_tutor, needs_plans, needs_products, limited hoặc null.</param>
/// <param name="Missing">Tên biến môi trường còn thiếu, khi Why là missing_config.</param>
public sealed record FeatureState(string Code, string Group, bool IsOn, bool IsEffective, string? Why, IReadOnlyList<string> Missing, bool PerPerson,
    string Audience, IReadOnlyList<FeaturePerson> People, int Percent, DateTime? OnAtUtc, DateTime? OffAtUtc, string Revision, DateTime? UpdatedAtUtc);

public sealed record FeatureChange(bool On, string? Audience, IReadOnlyList<Guid>? UserIds, int? Percent, DateTime? OnAtUtc, DateTime? OffAtUtc, string? Reason, string? Revision);

public sealed record FeatureHistoryItem(Guid Id, DateTime AtUtc, string? ActorEmail, FeatureRule Before, FeatureRule After, string Reason, IReadOnlyList<FeaturePerson> People);

public interface IFeatureAdminService
{
    Task<IReadOnlyList<FeatureState>> ListAsync(CancellationToken ct);
    Task<Result<FeatureState>> SaveAsync(Guid adminId, string code, FeatureChange change, string? ip, CancellationToken ct);
    Task<Result<IReadOnlyList<FeatureState>>> StopMoneyAsync(Guid adminId, string reason, string? ip, CancellationToken ct);
    Task<IReadOnlyList<FeatureHistoryItem>> HistoryAsync(string code, CancellationToken ct);

    /// <summary>Khóa cài đặt nào đang giữ giá trị không đọc được, nên hệ thống đang dùng mặc định.</summary>
    Task<IReadOnlyList<string>> BrokenSettingsAsync(CancellationToken ct);
}

public sealed class FeatureAdminService : IFeatureAdminService
{
    public const int MinReason = 5;
    public const int MaxPeople = 200;
    public const string AuditAction = "FEATURE_CHANGE";
    public const string AuditEntity = "Feature";

    private readonly AppDbContext _db;
    private readonly SettingsSnapshot _settings;
    private readonly IDateTimeProvider _clock;
    private readonly IAuditLogService _audit;
    private readonly IConfiguration _configuration;
    private readonly IAiTutor _ai;
    private readonly IEmailSender _email;
    private readonly IHumanCheck _human;
    private readonly PaymentOptions _payment;

    public FeatureAdminService(AppDbContext db, SettingsSnapshot settings, IDateTimeProvider clock, IAuditLogService audit, IConfiguration configuration,
        IAiTutor ai, IEmailSender email, IHumanCheck human, IOptions<PaymentOptions> payment)
    {
        (_db, _settings, _clock, _audit, _configuration) = (db, settings, clock, audit, configuration);
        (_ai, _email, _human, _payment) = (ai, email, human, payment.Value);
    }

    public async Task<IReadOnlyList<FeatureState>> ListAsync(CancellationToken ct)
    {
        // Trang quản trị phải thấy đúng giá trị vừa lưu, kể cả khi máy chủ khác lưu
        SettingsStamp.Bump();
        var settings = await _settings.LoadAsync(ct);
        var keys = FeatureCatalog.All.SelectMany(f => new[] { f.RuleKey, f.Existing?.Key }).OfType<string>().ToList();
        var changed = await _db.AppSettings.AsNoTracking().Where(s => keys.Contains(s.Key)).ToDictionaryAsync(s => s.Key, s => s.UpdatedAt, ct);
        var rules = FeatureCatalog.All.ToDictionary(f => f.Code, f => FeatureService.Read(f, settings));
        var people = await PeopleAsync(rules.Values.SelectMany(r => r.UserIds), ct);
        var now = _clock.UtcNow;
        var plans = PlanRules.Parse(settings.GetValueOrDefault(PlanRules.SettingKey));

        return FeatureCatalog.All.Select(feature =>
        {
            var rule = rules[feature.Code].Settle(now);
            var (why, missing) = Why(feature, rules[feature.Code], settings, rules, plans, now);
            return new FeatureState(feature.Code, feature.Group, rule.On, why is null or "limited", why, missing, feature.PerPerson, rule.Audience,
                rule.UserIds.Where(people.ContainsKey).Select(id => people[id]).ToList(), rule.Percent, rule.OnAtUtc, rule.OffAtUtc,
                FeatureService.Revision(feature, settings.GetValueOrDefault(feature.RuleKey), feature.Existing is { } e ? settings.GetValueOrDefault(e.Key) : null),
                changed.TryGetValue(feature.RuleKey, out var at) ? at : null);
        }).ToList();
    }

    private (string? Why, IReadOnlyList<string> Missing) Why(FeatureDefinition feature, FeatureRule rule, IReadOnlyDictionary<string, string> settings,
        Dictionary<string, FeatureRule> rules, PlanRules plans, DateTime now)
    {
        bool ai = feature.Code is FeatureCodes.AiTutor or FeatureCodes.AiExplain;
        if (ai && FeatureService.IsAiStopped(settings)) return ("emergency", []);
        if (!rule.IsOnAt(now)) return (rule.OnAtUtc > now ? "scheduled" : rule.OffAtUtc <= now ? "ended" : "off", []);
        if (feature.Code == FeatureCodes.AiExplain && !rules[FeatureCodes.AiTutor].IsOnAt(now)) return ("needs_tutor", []);

        var missing = Missing(feature.Code);
        if (missing.Count > 0) return ("missing_config", missing);
        if (ai && AiHealth.IsFailing) return ("provider_failing", []);
        if (feature.Code == FeatureCodes.Trial && (!plans.SellPro || !rules[FeatureCodes.Plans].IsOnAt(now) || plans.TrialDays <= 0)) return ("needs_plans", []);
        if (feature.Code == FeatureCodes.Plans && !plans.SellPro && !plans.SellMax) return ("needs_products", []);
        return (feature.PerPerson && rule.Audience != FeatureAudience.All ? "limited" : null, []);
    }

    private IReadOnlyList<string> Missing(string code)
    {
        IReadOnlyList<string> Of(string service) => ServiceCatalog.Missing(ServiceCatalog.Optional.Single(s => s.Key == service), _configuration);
        switch (code)
        {
            case FeatureCodes.AiTutor or FeatureCodes.AiExplain when _ai.ProviderName == FakeAiTutorProvider.Name:
                return Of("ai") is { Count: > 0 } names ? names : ["AiTutor__Provider"];
            case FeatureCodes.TopUp or FeatureCodes.Plans or FeatureCodes.Trial when !_payment.CanSell:
                // Problems() có biến viết sai chứ không thiếu, chỉ lấy tên biến
                return [.. Of("payment").Concat(_payment.Problems().Select(p => p.Split(' ')[0])).Distinct()];
            case FeatureCodes.Push:
                return Of("fcm");
            case FeatureCodes.WebFeedback when !_human.IsConfigured || !_email.IsConfigured:
                return [.. Of("turnstile"), .. Of("email")];
            default:
                return [];
        }
    }

    public async Task<Result<FeatureState>> SaveAsync(Guid adminId, string code, FeatureChange change, string? ip, CancellationToken ct)
    {
        static Result<FeatureState> Fail(string error, string message) => Result<FeatureState>.Failure(error, message);

        if (FeatureCatalog.Find(code) is not { } feature) return Fail("FEATURE_NOT_FOUND", "Không có chức năng này.");
        string reason = change.Reason?.Trim() ?? "";
        if (reason.Length is < MinReason or > 300) return Fail("REASON_REQUIRED", $"Bắt buộc nhập lý do, từ {MinReason} đến 300 ký tự.");

        var now = _clock.UtcNow;
        string audience = change.Audience ?? FeatureAudience.All;
        var ids = audience == FeatureAudience.People ? (change.UserIds ?? []).Distinct().ToList() : [];
        int percent = audience == FeatureAudience.Percent ? change.Percent ?? -1 : 100;
        if (!FeatureAudience.IsKnown(audience) || !feature.PerPerson && audience != FeatureAudience.All) return Fail("INVALID_AUDIENCE", "Chức năng này không chọn được theo từng người.");
        if (percent is < 0 or > 100) return Fail("INVALID_AUDIENCE", "Phần trăm phải từ 0 đến 100.");
        if (ids.Count > MaxPeople || audience == FeatureAudience.People && ids.Count == 0) return Fail("INVALID_AUDIENCE", $"Chọn từ 1 đến {MaxPeople} người.");
        if (ids.Count > 0 && await _db.Users.CountAsync(u => ids.Contains(u.Id), ct) != ids.Count) return Fail("USER_NOT_FOUND", "Có người trong danh sách không còn tài khoản.");
        DateTime? on = change.OnAtUtc?.ToUniversalTime(), off = change.OffAtUtc?.ToUniversalTime();
        if (on <= now || off <= now || on is not null && on == off) return Fail("INVALID_SCHEDULE", "Giờ hẹn phải ở tương lai, giờ bật và giờ tắt phải khác nhau.");

        var after = new FeatureRule { On = change.On, Audience = audience, UserIds = ids, Percent = percent, OnAtUtc = on, OffAtUtc = off };
        FeatureRule? before = null;
        bool saved = await _db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            _db.ChangeTracker.Clear();
            await using var tx = await _db.Database.BeginTransactionAsync(ct);
            var row = await _db.AppSettings.AsNoTracking().FirstOrDefaultAsync(s => s.Key == feature.RuleKey, ct);
            var existing = feature.Existing is { } e ? await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == e.Key, ct) : null;
            if (change.Revision is { } seen && seen != FeatureService.Revision(feature, row?.ValueJson, existing?.ValueJson)) return false;

            var known = new Dictionary<string, string>();
            if (row is not null) known[feature.RuleKey] = row.ValueJson;
            if (existing is not null) known[existing.Key] = existing.ValueJson;
            before = FeatureService.Read(feature, known).Settle(now);

            string json = JsonSerializer.Serialize(after);
            if (row is null)
            {
                _db.AppSettings.Add(new AppSetting { Key = feature.RuleKey, ValueJson = json, Description = "Công tắc ở trang Tính năng", CreatedAt = now, UpdatedAt = now });
            }
            else if (await _db.AppSettings.Where(s => s.Id == row.Id && s.UpdatedAt == row.UpdatedAt)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.ValueJson, json).SetProperty(x => x.UpdatedAt, now), ct) == 0)
            {
                return false;
            }

            if (feature.Existing is { } link)
            {
                if (existing is null) _db.AppSettings.Add(existing = new AppSetting { Key = link.Key, Description = link.Description, CreatedAt = now });
                existing.ValueJson = FeatureService.WriteExisting(link, existing.ValueJson, after.On);
                existing.MarkUpdated(now);
            }

            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Người khác vừa tạo đúng dòng này
                return false;
            }

            await _audit.RecordAsync(adminId, AuditAction, AuditEntity, feature.Code, new { feature = feature.Code, before, after, reason }, ip, ct);
            await tx.CommitAsync(ct);
            return true;
        });

        SettingsStamp.Bump();
        _db.ChangeTracker.Clear();
        if (!saved) return Fail("DATA_CHANGED", "Người khác vừa đổi công tắc này. Bạn tải lại trang rồi làm lại nhé.");
        return Result<FeatureState>.Success((await ListAsync(ct)).Single(f => f.Code == code));
    }

    public async Task<Result<IReadOnlyList<FeatureState>>> StopMoneyAsync(Guid adminId, string reason, string? ip, CancellationToken ct)
    {
        foreach (string code in new[] { FeatureCodes.TopUp, FeatureCodes.Plans })
        {
            // Giữ nguyên lựa chọn ai được dùng để lúc bật lại không mở nhầm cho mọi người
            var rule = FeatureService.Read(FeatureCatalog.Find(code)!, await _settings.LoadAsync(ct));
            var change = new FeatureChange(false, rule.Audience, rule.UserIds, rule.Percent, null, null, reason, null);
            var result = await SaveAsync(adminId, code, change, ip, ct);
            // Một người trong danh sách đã xóa tài khoản thì vẫn phải tắt được
            if (result.ErrorCode is "USER_NOT_FOUND" or "INVALID_AUDIENCE") result = await SaveAsync(adminId, code, change with { Audience = FeatureAudience.All }, ip, ct);
            if (!result.IsSuccess) return Result<IReadOnlyList<FeatureState>>.Failure(result.ErrorCode!, result.ErrorMessage!);
        }

        return Result<IReadOnlyList<FeatureState>>.Success(await ListAsync(ct));
    }

    public async Task<IReadOnlyList<FeatureHistoryItem>> HistoryAsync(string code, CancellationToken ct)
    {
        var rows = await (from log in _db.AuditLogs.AsNoTracking()
                          where log.Action == AuditAction && log.EntityType == AuditEntity && log.EntityId == code
                          orderby log.CreatedAt descending
                          select new { log.Id, log.CreatedAt, log.MetadataJson, Email = _db.Users.Where(u => u.Id == log.ActorUserId).Select(u => u.Email).FirstOrDefault() })
            .Take(20).ToListAsync(ct);
        var read = rows.Select(r => (Row: r, Change: ReadChange(r.MetadataJson))).Where(r => r.Change is not null).ToList();
        var people = await PeopleAsync(read.SelectMany(r => r.Change!.Before.UserIds.Concat(r.Change.After.UserIds)), ct);
        return read.Select(r => new FeatureHistoryItem(r.Row.Id, r.Row.CreatedAt, r.Row.Email, r.Change!.Before, r.Change.After, r.Change.Reason,
            r.Change.Before.UserIds.Concat(r.Change.After.UserIds).Distinct().Where(people.ContainsKey).Select(id => people[id]).ToList())).ToList();
    }

    private sealed record StoredChange(FeatureRule Before, FeatureRule After, string Reason);

    private static StoredChange? ReadChange(string? json)
    {
        try
        {
            var change = json is null ? null : JsonSerializer.Deserialize<StoredChange>(json, JsonSerializerOptions.Web);
            return change is { Before: not null, After: not null } ? change : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<string>> BrokenSettingsAsync(CancellationToken ct)
    {
        var settings = await _settings.LoadAsync(ct);
        var broken = SettingCatalog.All.Where(s => settings.TryGetValue(s.Key, out var json) && SettingCatalog.IsBroken(s, json)).Select(s => s.Key);
        var rules = FeatureCatalog.All.Where(f => settings.TryGetValue(f.RuleKey, out var json) && FeatureRule.Parse(json) is null).Select(f => f.RuleKey);
        return [.. broken, .. rules];
    }

    private async Task<Dictionary<Guid, FeaturePerson>> PeopleAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.Distinct().ToList();
        return wanted.Count == 0 ? [] : await _db.Users.AsNoTracking().Where(u => wanted.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new FeaturePerson(u.Id, u.Email ?? "", u.DisplayName), ct);
    }
}
