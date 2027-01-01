using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/quests")]
public sealed partial class AdminQuestsController(AppDbContext db, IDateTimeProvider clock) : ControllerBase
{
    public sealed record QuestRow(Guid Id, string Code, string Title, string Description, int Period, int RuleType,
        int TargetValue, int RewardCoins, int RewardGems, bool IsActive, int SortOrder, int ClaimedCount,
        DateTime UpdatedAt, string Version);

    public sealed record CreateQuestRequest(string Code, string Title, string Description, int Period, int RuleType,
        int TargetValue, int RewardCoins, int RewardGems, bool IsActive, int SortOrder, string Reason, Guid IdempotencyKey);

    public sealed record UpdateQuestRequest(string Title, string Description, int Period, int RuleType,
        int TargetValue, int RewardCoins, int RewardGems, bool IsActive, int SortOrder, string Reason, Guid IdempotencyKey, string Version);

    private static readonly HashSet<int> SupportedRules =
    [
        (int)AchievementRuleType.LessonsCompleted,
        (int)AchievementRuleType.TotalXp,
        (int)AchievementRuleType.PerfectLessons,
        (int)AchievementRuleType.CardsReviewed,
        (int)AchievementRuleType.SpeakingExercisesCompleted,
        (int)AchievementRuleType.PracticeSessionsCompleted,
    ];

    [GeneratedRegex("^[A-Z0-9_]{3,80}$")]
    private static partial Regex CodeRegex();

    [HttpGet]
    public async Task<IActionResult> List(string period = "all", string status = "all", CancellationToken ct = default)
    {
        if (period is not ("all" or "daily" or "weekly" or "monthly") || status is not ("all" or "active" or "inactive"))
            return Invalid();

        var query = db.QuestDefinitions.AsNoTracking();
        if (period != "all")
        {
            var p = period == "daily" ? QuestPeriod.Daily : period == "weekly" ? QuestPeriod.Weekly : QuestPeriod.Monthly;
            query = query.Where(q => q.Period == p);
        }
        if (status != "all")
        {
            var active = status == "active";
            query = query.Where(q => q.IsActive == active);
        }

        var rows = await query.OrderBy(q => q.Period).ThenBy(q => q.SortOrder).ThenBy(q => q.Code).ToListAsync(ct);
        var ids = rows.Select(q => q.Id).ToList();
        var counts = ids.Count == 0
            ? new Dictionary<Guid, int>()
            : await db.UserQuestProgresses.AsNoTracking()
                .Where(p => ids.Contains(p.QuestDefinitionId) && p.IsClaimed)
                .GroupBy(p => p.QuestDefinitionId)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.Key, x => x.Count, ct);

        return Ok(rows.Select(q => ToRow(q, counts.GetValueOrDefault(q.Id))).ToList());
    }

    [HttpPost]
    public async Task<IActionResult> Create(CreateQuestRequest request, CancellationToken ct)
    {
        var code = (request.Code ?? string.Empty).Trim().ToUpperInvariant();
        var title = (request.Title ?? string.Empty).Trim();
        var description = (request.Description ?? string.Empty).Trim();
        var reason = (request.Reason ?? string.Empty).Trim();

        if (!CodeRegex().IsMatch(code) || !ValidFields(title, description, request.Period, request.RuleType,
                request.TargetValue, request.RewardCoins, request.RewardGems, request.SortOrder, reason, request.IdempotencyKey))
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new
        {
            code, title, description, request.Period, request.RuleType,
            request.TargetValue, request.RewardCoins, request.RewardGems, request.IsActive, request.SortOrder, reason
        });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "QUEST_CREATE" && audit.EntityType == "QuestDefinition" && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature &&
                    Guid.TryParse(audit.EntityId, out var existingId))
                {
                    var existing = await db.QuestDefinitions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == existingId, ct);
                    if (existing is not null) return Created($"/api/admin/quests/{existing.Id}", ToRow(existing, 0));
                }
            }
            return Problem(title: "QUEST_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: 409);
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (await db.QuestDefinitions.IgnoreQueryFilters().AsNoTracking().AnyAsync(q => q.Code == code, ct))
                    return Problem(title: "QUEST_CODE_EXISTS", detail: "Mã nhiệm vụ này đã tồn tại.", statusCode: 409);

                var now = clock.UtcNow;
                var quest = new QuestDefinition
                {
                    Code = code,
                    Title = title,
                    Description = description,
                    Period = (QuestPeriod)request.Period,
                    RuleType = (AchievementRuleType)request.RuleType,
                    TargetValue = request.TargetValue,
                    RewardCoins = request.RewardCoins,
                    RewardGems = request.RewardGems,
                    IsActive = request.IsActive,
                    SortOrder = request.SortOrder,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                db.QuestDefinitions.Add(quest);
                db.AuditLogs.Add(new AuditLog
                {
                    Id = request.IdempotencyKey,
                    ActorUserId = actor,
                    Action = "QUEST_CREATE",
                    EntityType = "QuestDefinition",
                    EntityId = quest.Id.ToString(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    MetadataJson = JsonSerializer.Serialize(new
                    {
                        request = signature,
                        reason,
                        code = quest.Code,
                        after = Snapshot(quest)
                    })
                });
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return Created($"/api/admin/quests/{quest.Id}", ToRow(quest, 0));
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                if (await Replay() is { } replayed) return replayed;
                if (await db.QuestDefinitions.IgnoreQueryFilters().AsNoTracking().AnyAsync(q => q.Code == code, ct))
                    return Problem(title: "QUEST_CODE_EXISTS", detail: "Mã nhiệm vụ này đã tồn tại.", statusCode: 409);
                return Changed();
            }
        });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, UpdateQuestRequest request, CancellationToken ct)
    {
        var title = (request.Title ?? string.Empty).Trim();
        var description = (request.Description ?? string.Empty).Trim();
        var reason = (request.Reason ?? string.Empty).Trim();

        if (string.IsNullOrWhiteSpace(request.Version) || !ValidFields(title, description, request.Period, request.RuleType,
                request.TargetValue, request.RewardCoins, request.RewardGems, request.SortOrder, reason, request.IdempotencyKey))
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new
        {
            title, description, request.Period, request.RuleType,
            request.TargetValue, request.RewardCoins, request.RewardGems, request.IsActive, request.SortOrder, reason, request.Version
        });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "QUEST_UPDATE" && audit.EntityType == "QuestDefinition" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var original) && original.GetString() == signature)
                    return NoContent();
            }
            return Problem(title: "QUEST_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: 409);
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var quest = await db.QuestDefinitions.FirstOrDefaultAsync(q => q.Id == id, ct);
                if (quest is null) return NotFound();
                if (VersionOf(quest) != request.Version) return await Replay() ?? Changed();

                var before = Snapshot(quest);
                var changed = quest.Title != title || quest.Description != description || (int)quest.Period != request.Period ||
                    (int)quest.RuleType != request.RuleType || quest.TargetValue != request.TargetValue ||
                    quest.RewardCoins != request.RewardCoins || quest.RewardGems != request.RewardGems ||
                    quest.IsActive != request.IsActive || quest.SortOrder != request.SortOrder;
                if (!changed) return Problem(title: "QUEST_UNCHANGED", detail: "Không có thay đổi nào cần lưu cho nhiệm vụ này.", statusCode: 400);

                var now = clock.UtcNow;
                quest.Title = title;
                quest.Description = description;
                quest.Period = (QuestPeriod)request.Period;
                quest.RuleType = (AchievementRuleType)request.RuleType;
                quest.TargetValue = request.TargetValue;
                quest.RewardCoins = request.RewardCoins;
                quest.RewardGems = request.RewardGems;
                quest.IsActive = request.IsActive;
                quest.SortOrder = request.SortOrder;
                quest.MarkUpdated(now);

                db.AuditLogs.Add(new AuditLog
                {
                    Id = request.IdempotencyKey,
                    ActorUserId = actor,
                    Action = "QUEST_UPDATE",
                    EntityType = "QuestDefinition",
                    EntityId = quest.Id.ToString(),
                    CreatedAt = now,
                    UpdatedAt = now,
                    IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
                    MetadataJson = JsonSerializer.Serialize(new
                    {
                        request = signature,
                        reason,
                        code = quest.Code,
                        before,
                        after = Snapshot(quest)
                    })
                });
                await db.SaveChangesAsync(ct);
                await transaction.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    private static bool ValidFields(string title, string description, int period, int ruleType,
        int targetValue, int rewardCoins, int rewardGems, int sortOrder, string reason, Guid idempotencyKey) =>
        idempotencyKey != Guid.Empty &&
        reason.Length is >= 5 and <= 300 &&
        title.Length is >= 2 and <= 160 &&
        description.Length <= 400 &&
        period is (int)QuestPeriod.Daily or (int)QuestPeriod.Weekly or (int)QuestPeriod.Monthly &&
        SupportedRules.Contains(ruleType) &&
        targetValue is >= 1 and <= 100_000 &&
        rewardCoins is >= 0 and <= 100_000 &&
        rewardGems is >= 0 and <= 10_000 &&
        rewardCoins + rewardGems > 0 &&
        sortOrder is >= 0 and <= 10_000;

    private static object Snapshot(QuestDefinition q) => new
    {
        title = q.Title,
        description = q.Description,
        period = (int)q.Period,
        ruleType = (int)q.RuleType,
        targetValue = q.TargetValue,
        rewardCoins = q.RewardCoins,
        rewardGems = q.RewardGems,
        isActive = q.IsActive,
        sortOrder = q.SortOrder
    };

    private static string VersionOf(QuestDefinition q)
    {
        var raw = JsonSerializer.Serialize(new
        {
            q.Id, q.Code, q.Title, q.Description, Period = (int)q.Period, RuleType = (int)q.RuleType,
            q.TargetValue, q.RewardCoins, q.RewardGems, q.IsActive, q.SortOrder, UpdatedUs = q.UpdatedAt.Ticks / 10
        });
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    private static QuestRow ToRow(QuestDefinition q, int claimedCount) =>
        new(q.Id, q.Code, q.Title, q.Description, (int)q.Period, (int)q.RuleType,
            q.TargetValue, q.RewardCoins, q.RewardGems, q.IsActive, q.SortOrder, claimedCount, q.UpdatedAt, VersionOf(q));

    private static bool IsConflict(Exception ex) => ex is DbUpdateConcurrencyException ||
        ex is Npgsql.PostgresException { SqlState: "40001" or "40P01" } ||
        ex is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } ||
        ex is System.Data.Common.DbException { ErrorCode: 5 or 6 } ||
        ex is DbUpdateException update && (update.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true ||
            update.InnerException is System.Data.Common.DbException { ErrorCode: 5 or 6 });

    private IActionResult Invalid() => Problem(title: "INVALID_QUEST_CHANGE", detail: "Kiểm tra lại mã, tiêu đề, chu kỳ, loại mục tiêu, phần thưởng, thứ tự và lý do (5 đến 300 ký tự).", statusCode: 400);
    private IActionResult Changed() => Problem(title: "QUEST_CHANGED", detail: "Nhiệm vụ này vừa được thay đổi ở nơi khác. Tải lại trang trước khi lưu.", statusCode: 409);
}
