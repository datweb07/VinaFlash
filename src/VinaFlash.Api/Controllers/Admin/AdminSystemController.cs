using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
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

    public AdminSystemController(
        AppDbContext db,
        IAuditLogService audit,
        IDateTimeProvider clock,
        IValidator<UpsertAchievementRequest> achievementValidator)
    {
        _db = db;
        _audit = audit;
        _clock = clock;
        _achievementValidator = achievementValidator;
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

    [HttpGet("settings")]
    [ProducesResponseType(typeof(IReadOnlyList<AppSettingDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetSettings(CancellationToken ct)
    {
        var settings = await _db.AppSettings
            .AsNoTracking()
            .OrderBy(s => s.Key)
            .Select(s => new AppSettingDto(s.Key, s.ValueJson, s.Description, s.UpdatedAt))
            .ToListAsync(ct);

        return Ok(settings);
    }

    [HttpPut("settings/{key}")]
    [ProducesResponseType(typeof(AppSettingDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> UpsertSetting(string key, [FromBody] UpdateAppSettingRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(request.ValueJson))
            return Problem(title: "INVALID_SETTING", detail: "Key và ValueJson không được rỗng.", statusCode: StatusCodes.Status400BadRequest);

        var normalizedKey = key.Trim();
        var now = _clock.UtcNow;
        var setting = await _db.AppSettings.FirstOrDefaultAsync(s => s.Key == normalizedKey, ct);

        if (setting is null)
        {
            setting = new AppSetting
            {
                Key = normalizedKey,
                ValueJson = request.ValueJson.Trim(),
                Description = request.Description?.Trim(),
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.AppSettings.Add(setting);
        }
        else
        {
            setting.ValueJson = request.ValueJson.Trim();
            if (request.Description is not null) setting.Description = request.Description.Trim();
            setting.MarkUpdated(now);
        }

        await _db.SaveChangesAsync(ct);
        await _audit.RecordAsync(User.GetUserId(), "SETTING_UPDATE", "AppSetting", normalizedKey, new { setting.ValueJson }, HttpContext.Connection.RemoteIpAddress?.ToString(), ct);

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

    [HttpGet("audit-logs")]
    [ProducesResponseType(typeof(PagedResult<AuditLogDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAuditLogs(
        [FromQuery] string? action,
        [FromQuery] string? entityType,
        [FromQuery] Guid? actorUserId,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 30,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _db.AuditLogs.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(action))
            query = query.Where(a => a.Action == action.Trim());
        if (!string.IsNullOrWhiteSpace(entityType))
            query = query.Where(a => a.EntityType == entityType.Trim());
        if (actorUserId.HasValue)
            query = query.Where(a => a.ActorUserId == actorUserId.Value);

        int totalCount = await query.CountAsync(ct);
        var logs = await query
            .OrderByDescending(a => a.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var actorIds = logs.Select(l => l.ActorUserId).Distinct().ToList();
        var emailMap = await _db.Users
            .AsNoTracking()
            .Where(u => actorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.Email, ct);

        var items = logs.Select(l => new AuditLogDto(
            l.Id, l.ActorUserId, emailMap.GetValueOrDefault(l.ActorUserId),
            l.Action, l.EntityType, l.EntityId, l.MetadataJson, l.IpAddress, l.CreatedAt)).ToList();

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResult<AuditLogDto>(items, page, pageSize, totalCount, totalPages));
    }
}
