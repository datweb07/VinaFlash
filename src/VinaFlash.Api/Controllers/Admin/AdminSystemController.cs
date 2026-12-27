using System.Globalization;
using System.Text;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Features;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin")]
public sealed class AdminSystemController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IAuditLogService _audit;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<UpsertAchievementRequest> _achievementValidator;
    private readonly IFeatureService _features;

    public AdminSystemController(
        AppDbContext db,
        IAuditLogService audit,
        IDateTimeProvider clock,
        IValidator<UpsertAchievementRequest> achievementValidator,
        IFeatureService features)
    {
        _db = db;
        _audit = audit;
        _clock = clock;
        _achievementValidator = achievementValidator;
        _features = features;
    }

    // ==================== ACHIEVEMENTS ====================

    [HttpGet("achievements")]
    [ProducesResponseType(typeof(IReadOnlyList<AdminAchievementDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAchievements(CancellationToken ct)
    {
        var items = await _db.Achievements
            .AsNoTracking()
            .OrderBy(a => a.RuleType)
            .ThenBy(a => a.Threshold)
            .Select(a => new AdminAchievementDto(
                a.Id, a.Code, a.Title, a.Description, a.IconName, a.RuleType, a.Threshold, a.IsActive,
                a.UserAchievements.Count))
            .ToListAsync(ct);

        return Ok(items);
    }

    [HttpPost("achievements")]
    [ProducesResponseType(typeof(AdminAchievementDto), StatusCodes.Status201Created)]
    public async Task<IActionResult> CreateAchievement([FromBody] UpsertAchievementRequest request, CancellationToken ct)
    {
        var validation = await _achievementValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var code = request.Code.Trim().ToUpperInvariant();
        if (await _db.Achievements.IgnoreQueryFilters().AnyAsync(a => a.Code == code, ct))
            return Problem(title: "CODE_EXISTS", detail: $"Mã thành tích '{code}' đã tồn tại.", statusCode: StatusCodes.Status409Conflict);

        var now = _clock.UtcNow;
        var entity = new Achievement
        {
            Code = code,
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            IconName = request.IconName.Trim(),
            RuleType = request.RuleType,
            Threshold = request.Threshold,
            IsActive = request.IsActive,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Achievements.Add(entity);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "ACHIEVEMENT_CREATE", "Achievement", entity.Id.ToString(), new { entity.Code, entity.Title }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return StatusCode(StatusCodes.Status201Created, new AdminAchievementDto(
            entity.Id, entity.Code, entity.Title, entity.Description, entity.IconName, entity.RuleType, entity.Threshold, entity.IsActive, 0));
    }

    [HttpPut("achievements/{id:guid}")]
    [ProducesResponseType(typeof(AdminAchievementDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpdateAchievement(Guid id, [FromBody] UpsertAchievementRequest request, CancellationToken ct)
    {
        var validation = await _achievementValidator.ValidateAsync(request, ct);
        if (!validation.IsValid) return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));

        var entity = await _db.Achievements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (entity is null) return NotFound();

        entity.Code = request.Code.Trim().ToUpperInvariant();
        entity.Title = request.Title.Trim();
        entity.Description = request.Description.Trim();
        entity.IconName = request.IconName.Trim();
        entity.RuleType = request.RuleType;
        entity.Threshold = request.Threshold;
        entity.IsActive = request.IsActive;
        entity.MarkUpdated(_clock.UtcNow);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "ACHIEVEMENT_UPDATE", "Achievement", entity.Id.ToString(), new { entity.Code, entity.IsActive }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

        return Ok(new AdminAchievementDto(
            entity.Id, entity.Code, entity.Title, entity.Description, entity.IconName, entity.RuleType, entity.Threshold, entity.IsActive, 0));
    }

    [HttpDelete("achievements/{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> DeleteAchievement(Guid id, CancellationToken ct)
    {
        var entity = await _db.Achievements.FirstOrDefaultAsync(a => a.Id == id, ct);
        if (entity is null) return NotFound();

        entity.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "ACHIEVEMENT_DELETE", "Achievement", id.ToString(), new { entity.Code }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return NoContent();
    }

    // ==================== APP SETTINGS & FEATURE FLAGS ====================

    /// <summary>Không liệt kê dấu mốc dữ liệu mẫu và công tắc của trang Tính năng.</summary>
    [HttpGet("settings")]
    [ProducesResponseType(typeof(IReadOnlyList<AppSettingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
    {
        var settings = await _db.AppSettings.AsNoTracking().OrderBy(s => s.Key).ToListAsync(ct);
        return Ok(settings.Where(s => !SettingCatalog.IsInternal(s.Key) && !s.Key.StartsWith(FeatureDefinition.RulePrefix, StringComparison.Ordinal))
            .Select(s => new AppSettingDto(s.Key, s.ValueJson, s.Description, s.UpdatedAt)));
    }

    [HttpPut("settings/{key}")]
    [ProducesResponseType(typeof(AppSettingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertSetting(string key, [FromBody] UpdateAppSettingRequest request, CancellationToken ct)
    {
        if (SettingCatalog.Find(key.Trim()) is not { Editable: true } definition)
        {
            return Problem(title: "SETTING_NOT_EDITABLE", detail: "Mục này không sửa được ở trang Cài đặt.", statusCode: StatusCodes.Status400BadRequest);
        }
        if (string.IsNullOrWhiteSpace(request.ValueJson) || SettingCatalog.IsBroken(definition, request.ValueJson))
        {
            return Problem(title: "INVALID_SETTING", detail: "Giá trị không hợp lệ hoặc nằm ngoài khoảng cho phép.", statusCode: StatusCodes.Status400BadRequest);
        }
        // Trang cũ gửi lý do trong ô mô tả nên không bắt buộc, nhưng đã gửi lý do thì phải đủ dài
        string? reason = request.Reason?.Trim();
        if (reason is { Length: < FeatureAdminService.MinReason or > 300 })
        {
            return Problem(title: "REASON_REQUIRED", detail: $"Lý do cần từ {FeatureAdminService.MinReason} đến 300 ký tự.", statusCode: StatusCodes.Status400BadRequest);
        }

        var now = _clock.UtcNow;
        string value = request.ValueJson.Trim();
        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == definition.Key, ct);
        if (request.UpdatedAtUtc is { } seen && setting is not null && Math.Abs((setting.UpdatedAt - (seen.Kind == DateTimeKind.Unspecified ? seen : seen.ToUniversalTime())).TotalMilliseconds) > 1)
        {
            return Problem(title: "DATA_CHANGED", detail: "Người khác vừa đổi mục này. Bạn tải lại trang rồi làm lại nhé.", statusCode: StatusCodes.Status409Conflict);
        }

        string? before = setting?.ValueJson;
        if (setting is null)
        {
            setting = new AppSetting { Key = definition.Key, CreatedAt = now };
            _db.AppSettings.Add(setting);
        }
        setting.ValueJson = value;
        if (request.Description is not null) setting.Description = request.Description.Trim();
        setting.MarkUpdated(now);

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "SETTING_UPDATE", "AppSetting", definition.Key,
            new { setting = definition.Key, before = SettingsSnapshot.ReadJson(before), after = SettingsSnapshot.ReadJson(value), reason }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        if (definition.Key == "heartsEnabled") await _features.ForgetScheduleAsync(FeatureCodes.Hearts, ct);

        return Ok(new AppSettingDto(setting.Key, setting.ValueJson, setting.Description, setting.UpdatedAt));
    }

    // ==================== VIỆC ĐỊNH KỲ ====================

    [HttpGet("job-runs")]
    public async Task<IActionResult> GetJobRuns(CancellationToken ct)
    {
        var runs = await _db.JobRuns.AsNoTracking()
            .OrderByDescending(j => j.StartedAtUtc)
            .Take(50)
            .ToListAsync(ct);

        return Ok(runs.Select(j => new
        {
            j.Id,
            j.JobName,
            status = j.Status.ToString(),
            j.StartedAtUtc,
            j.FinishedAtUtc,
            j.ProcessedCount,
            j.FailedCount,
            j.Summary,
            j.Error
        }));
    }

    // ==================== AUDIT LOGS ====================

    /// <summary>Ngày lọc theo giờ Việt Nam, tính cả ngày đầu lẫn ngày cuối.</summary>
    private IQueryable<AuditLog> FilterLogs(string? action, string? entityType, Guid? actorUserId, DateOnly? from, DateOnly? to)
    {
        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action)) query = query.Where(a => a.Action == action.Trim());
        if (!string.IsNullOrWhiteSpace(entityType)) query = query.Where(a => a.EntityType == entityType.Trim());
        if (actorUserId.HasValue) query = query.Where(a => a.ActorUserId == actorUserId.Value);
        if (from is { } first)
        {
            var start = PaymentRules.FromVietnamTime(first.ToDateTime(TimeOnly.MinValue));
            query = query.Where(a => a.CreatedAt >= start);
        }
        if (to is { } last && last < DateOnly.MaxValue)
        {
            var end = PaymentRules.FromVietnamTime(last.AddDays(1).ToDateTime(TimeOnly.MinValue));
            query = query.Where(a => a.CreatedAt < end);
        }
        return query;
    }

    private Task<Dictionary<Guid, string?>> EmailsAsync(IEnumerable<Guid> ids, CancellationToken ct)
    {
        var wanted = ids.Distinct().ToList();
        return _db.Users.AsNoTracking().Where(u => wanted.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Email, ct);
    }

    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] Guid? actorUserId,
        [FromQuery] DateOnly? from = null,
        [FromQuery] DateOnly? to = null,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = FilterLogs(action, entityType, actorUserId, from, to);
        int totalCount = await query.CountAsync(ct);
        var logs = await query.OrderByDescending(a => a.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        var emails = await EmailsAsync(logs.Select(l => l.ActorUserId), ct);
        var items = logs.Select(l => new AuditLogDto(
            l.Id, l.ActorUserId, emails.GetValueOrDefault(l.ActorUserId),
            l.Action, l.EntityType, l.EntityId, l.MetadataJson, l.IpAddress, l.CreatedAt)).ToList();

        return Ok(new PagedResult<AuditLogDto>(items, page, pageSize, totalCount, (int)Math.Ceiling(totalCount / (double)pageSize)));
    }

    private const int MaxExportRows = 20_000;

    /// <summary>Tệp để lưu trữ hoặc gửi kế toán. Không kèm địa chỉ mạng của người thao tác.</summary>
    [HttpGet("audit-logs/export")]
    [Produces("text/csv")]
    public async Task<IActionResult> ExportAuditLogs([FromQuery] string? action, [FromQuery] string? entityType, [FromQuery] Guid? actorUserId,
        [FromQuery] DateOnly? from, [FromQuery] DateOnly? to, CancellationToken ct)
    {
        var logs = await FilterLogs(action, entityType, actorUserId, from, to).OrderByDescending(a => a.CreatedAt).Take(MaxExportRows + 1).ToListAsync(ct);
        if (logs.Count > MaxExportRows)
        {
            return Problem(title: "EXPORT_TOO_LARGE", detail: "Có quá nhiều dòng để tải một lần. Bạn chọn khoảng ngày ngắn hơn nhé.", statusCode: StatusCodes.Status400BadRequest);
        }

        var emails = await EmailsAsync(logs.Select(l => l.ActorUserId), ct);
        var csv = new StringBuilder("Thời gian (giờ Việt Nam),Người thao tác,Thao tác,Loại,Mã đối tượng,Chi tiết\r\n");
        foreach (var log in logs)
        {
            csv.AppendJoin(',', new[]
            {
                PaymentRules.ToVietnamTime(log.CreatedAt).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                emails.GetValueOrDefault(log.ActorUserId), log.Action, log.EntityType, log.EntityId, log.MetadataJson
            }.Select(AdminPaymentsController.CsvCell)).Append("\r\n");
        }

        await _audit.RecordAsync(User.GetUserId(), "AUDIT_EXPORT", "AuditLog", null, new { action, entityType, from, to, rows = logs.Count }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);
        return File([.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())], "text/csv; charset=utf-8",
            $"nhat-ky-{PaymentRules.ToVietnamTime(_clock.UtcNow):yyyyMMdd}.csv");
    }
}
