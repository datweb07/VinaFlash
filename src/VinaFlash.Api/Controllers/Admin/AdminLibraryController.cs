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
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.RichContent;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/library")]
public sealed partial class AdminLibraryController(AppDbContext db, IDateTimeProvider clock) : ControllerBase
{
    public sealed record StoryRow(Guid Id, string Slug, string Title, string Subtitle, int CefrLevel, string Topic,
        bool IsDialogue, int EstimatedMinutes, long EstimatedBytes, bool IsPublished,
        IReadOnlyList<StoryLineDto> Lines, IReadOnlyList<StoryQuestionDto> Questions, DateTime UpdatedAt, string Version);

    public sealed record StorySaveRequest(string? Slug, string Title, string Subtitle, int CefrLevel, string Topic,
        bool IsDialogue, int EstimatedMinutes, bool IsPublished, IReadOnlyList<StoryLineDto> Lines,
        IReadOnlyList<StoryQuestionDto> Questions, string Reason, Guid IdempotencyKey, string? Version);

    public sealed record DictionaryRow(Guid Id, string Word, string Ipa, string PartOfSpeech, string MeaningVi,
        string? ExampleEn, string? ExampleVi, int CefrLevel, DateTime UpdatedAt, string Version);

    public sealed record DictionarySaveRequest(string Word, string Ipa, string PartOfSpeech, string MeaningVi,
        string? ExampleEn, string? ExampleVi, int CefrLevel, string Reason, Guid IdempotencyKey, string? Version);

    public sealed record SpotlightRow(Guid Id, DateOnly FeatureDate, bool IsIdiom, string Expression, string Ipa,
        string MeaningVi, string ExampleEn, string ExampleVi, string? UsageTipVi, int CefrLevel, DateTime UpdatedAt, string Version);

    public sealed record SpotlightSaveRequest(DateOnly FeatureDate, bool IsIdiom, string Expression, string Ipa,
        string MeaningVi, string ExampleEn, string ExampleVi, string? UsageTipVi, int CefrLevel,
        string Reason, Guid IdempotencyKey, string? Version);

    public sealed record DeleteRequest(string Reason, Guid IdempotencyKey, string Version);

    [GeneratedRegex("^[a-z0-9]+(?:-[a-z0-9]+)*$")]
    private static partial Regex SlugRegex();

    // ==================== STORIES ====================

    [HttpGet("stories")]
    public async Task<IActionResult> ListStories(string level = "all", string status = "all", string? search = null,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (status is not ("all" or "published" or "draft") || !TryParseLevelFilter(level, out var cefr))
            return Invalid();

        var query = db.StoryReadings.AsNoTracking();
        if (cefr.HasValue) query = query.Where(s => s.CefrLevel == cefr.Value);
        if (status != "all") query = query.Where(s => s.IsPublished == (status == "published"));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(s => s.Title.ToLower().Contains(term) || s.Slug.ToLower().Contains(term) || s.Topic.ToLower().Contains(term));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(s => s.CefrLevel).ThenBy(s => s.Title).ThenBy(s => s.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<StoryRow>(rows.Select(ToStoryRow).ToList(), page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPost("stories")]
    public async Task<IActionResult> CreateStory(StorySaveRequest request, CancellationToken ct)
    {
        var slug = (request.Slug ?? string.Empty).Trim().ToLowerInvariant();
        if (slug.Length is < 2 or > 120 || !SlugRegex().IsMatch(slug) || !NormalizeStory(request, out var s))
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { slug, s.Title, s.Subtitle, s.CefrLevel, s.Topic, s.IsDialogue, s.EstimatedMinutes, s.IsPublished, s.LinesJson, s.QuestionsJson, s.Reason });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_STORY_CREATE" && audit.EntityType == "StoryReading" && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature && Guid.TryParse(audit.EntityId, out var existingId))
                {
                    var existing = await db.StoryReadings.AsNoTracking().FirstOrDefaultAsync(x => x.Id == existingId, ct);
                    if (existing is not null) return Created($"/api/admin/library/stories/{existing.Id}", ToStoryRow(existing));
                }
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (await db.StoryReadings.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Slug == slug, ct))
                    return Problem(title: "LIBRARY_SLUG_EXISTS", detail: "Đường dẫn slug của truyện này đã tồn tại.", statusCode: 409);

                var now = clock.UtcNow;
                var entity = new StoryReading
                {
                    Slug = slug, Title = s.Title, Subtitle = s.Subtitle, CefrLevel = (CefrLevel)s.CefrLevel,
                    Topic = s.Topic, IsDialogue = s.IsDialogue, EstimatedMinutes = s.EstimatedMinutes,
                    EstimatedBytes = EstimateBytes(s.Title, s.Subtitle, s.LinesJson, s.QuestionsJson),
                    IsPublished = s.IsPublished, LinesJson = s.LinesJson, QuestionsJson = s.QuestionsJson,
                    CreatedAt = now, UpdatedAt = now
                };
                db.StoryReadings.Add(entity);
                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_STORY_CREATE", "StoryReading", entity.Id, now,
                    new { request = signature, reason = s.Reason, slug, after = StorySnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return Created($"/api/admin/library/stories/{entity.Id}", ToStoryRow(entity));
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                if (await Replay() is { } replayed) return replayed;
                if (await db.StoryReadings.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Slug == slug, ct))
                    return Problem(title: "LIBRARY_SLUG_EXISTS", detail: "Đường dẫn slug của truyện này đã tồn tại.", statusCode: 409);
                return Changed();
            }
        });
    }

    [HttpPut("stories/{id:guid}")]
    public async Task<IActionResult> UpdateStory(Guid id, StorySaveRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Version) || !NormalizeStory(request, out var s)) return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { s.Title, s.Subtitle, s.CefrLevel, s.Topic, s.IsDialogue, s.EstimatedMinutes, s.IsPublished, s.LinesJson, s.QuestionsJson, s.Reason, request.Version });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_STORY_UPDATE" && audit.EntityType == "StoryReading" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature) return NoContent();
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await db.StoryReadings.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null) return NotFound();
                if (StoryVersion(entity) != request.Version) return await Replay() ?? Changed();

                var changed = entity.Title != s.Title || entity.Subtitle != s.Subtitle || (int)entity.CefrLevel != s.CefrLevel ||
                    entity.Topic != s.Topic || entity.IsDialogue != s.IsDialogue || entity.EstimatedMinutes != s.EstimatedMinutes ||
                    entity.IsPublished != s.IsPublished ||
                    JsonSerializer.Serialize(ParseList<StoryLineDto>(entity.LinesJson)) != s.LinesJson ||
                    JsonSerializer.Serialize(ParseList<StoryQuestionDto>(entity.QuestionsJson)) != s.QuestionsJson;
                if (!changed) return Unchanged();

                var before = StorySnapshot(entity);
                var now = clock.UtcNow;
                entity.Title = s.Title;
                entity.Subtitle = s.Subtitle;
                entity.CefrLevel = (CefrLevel)s.CefrLevel;
                entity.Topic = s.Topic;
                entity.IsDialogue = s.IsDialogue;
                entity.EstimatedMinutes = s.EstimatedMinutes;
                entity.EstimatedBytes = EstimateBytes(s.Title, s.Subtitle, s.LinesJson, s.QuestionsJson);
                entity.IsPublished = s.IsPublished;
                entity.LinesJson = s.LinesJson;
                entity.QuestionsJson = s.QuestionsJson;
                entity.MarkUpdated(now);

                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_STORY_UPDATE", "StoryReading", entity.Id, now,
                    new { request = signature, reason = s.Reason, slug = entity.Slug, before, after = StorySnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    // ==================== DICTIONARY ====================

    [HttpGet("dictionary")]
    public async Task<IActionResult> ListDictionary(string level = "all", string? search = null,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (!TryParseLevelFilter(level, out var cefr)) return Invalid();

        var query = db.DictionaryEntries.AsNoTracking();
        if (cefr.HasValue) query = query.Where(d => d.CefrLevel == cefr.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(d => d.Word.ToLower().Contains(term) || d.MeaningVi.ToLower().Contains(term));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(d => d.Word).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<DictionaryRow>(rows.Select(ToDictRow).ToList(), page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPost("dictionary")]
    public async Task<IActionResult> CreateWord(DictionarySaveRequest request, CancellationToken ct)
    {
        if (!NormalizeDict(request, out var d)) return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { d.Word, d.Ipa, d.PartOfSpeech, d.MeaningVi, d.ExampleEn, d.ExampleVi, d.CefrLevel, d.Reason });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_WORD_CREATE" && audit.EntityType == "DictionaryEntry" && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature && Guid.TryParse(audit.EntityId, out var existingId))
                {
                    var existing = await db.DictionaryEntries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == existingId, ct);
                    if (existing is not null) return Created($"/api/admin/library/dictionary/{existing.Id}", ToDictRow(existing));
                }
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (await db.DictionaryEntries.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Word.ToLower() == d.Word, ct))
                    return Problem(title: "LIBRARY_WORD_EXISTS", detail: "Mục từ điển này đã tồn tại.", statusCode: 409);

                var now = clock.UtcNow;
                var entity = new DictionaryEntry
                {
                    Word = d.Word, Ipa = d.Ipa, PartOfSpeech = d.PartOfSpeech, MeaningVi = d.MeaningVi,
                    ExampleEn = d.ExampleEn, ExampleVi = d.ExampleVi, CefrLevel = (CefrLevel)d.CefrLevel,
                    CreatedAt = now, UpdatedAt = now
                };
                db.DictionaryEntries.Add(entity);
                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_WORD_CREATE", "DictionaryEntry", entity.Id, now,
                    new { request = signature, reason = d.Reason, word = entity.Word, after = DictSnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return Created($"/api/admin/library/dictionary/{entity.Id}", ToDictRow(entity));
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                if (await Replay() is { } replayed) return replayed;
                if (await db.DictionaryEntries.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Word.ToLower() == d.Word, ct))
                    return Problem(title: "LIBRARY_WORD_EXISTS", detail: "Mục từ điển này đã tồn tại.", statusCode: 409);
                return Changed();
            }
        });
    }

    [HttpPut("dictionary/{id:guid}")]
    public async Task<IActionResult> UpdateWord(Guid id, DictionarySaveRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Version) || !NormalizeDict(request, out var d)) return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { d.Word, d.Ipa, d.PartOfSpeech, d.MeaningVi, d.ExampleEn, d.ExampleVi, d.CefrLevel, d.Reason, request.Version });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_WORD_UPDATE" && audit.EntityType == "DictionaryEntry" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature) return NoContent();
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await db.DictionaryEntries.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null) return NotFound();
                if (DictVersion(entity) != request.Version) return await Replay() ?? Changed();

                if (!string.Equals(entity.Word, d.Word, StringComparison.OrdinalIgnoreCase) &&
                    await db.DictionaryEntries.IgnoreQueryFilters().AsNoTracking().AnyAsync(x => x.Id != id && x.Word.ToLower() == d.Word, ct))
                    return Problem(title: "LIBRARY_WORD_EXISTS", detail: "Mục từ điển này đã tồn tại.", statusCode: 409);

                var changed = entity.Word != d.Word || entity.Ipa != d.Ipa || entity.PartOfSpeech != d.PartOfSpeech ||
                    entity.MeaningVi != d.MeaningVi || entity.ExampleEn != d.ExampleEn || entity.ExampleVi != d.ExampleVi ||
                    (int)entity.CefrLevel != d.CefrLevel;
                if (!changed) return Unchanged();

                var before = DictSnapshot(entity);
                var now = clock.UtcNow;
                entity.Word = d.Word;
                entity.Ipa = d.Ipa;
                entity.PartOfSpeech = d.PartOfSpeech;
                entity.MeaningVi = d.MeaningVi;
                entity.ExampleEn = d.ExampleEn;
                entity.ExampleVi = d.ExampleVi;
                entity.CefrLevel = (CefrLevel)d.CefrLevel;
                entity.MarkUpdated(now);

                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_WORD_UPDATE", "DictionaryEntry", entity.Id, now,
                    new { request = signature, reason = d.Reason, word = entity.Word, before, after = DictSnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    [HttpPost("dictionary/{id:guid}/delete")]
    public async Task<IActionResult> DeleteWord(Guid id, DeleteRequest request, CancellationToken ct)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) || reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { id, reason, request.Version });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_WORD_DELETE" && audit.EntityType == "DictionaryEntry" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature) return NoContent();
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await db.DictionaryEntries.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null) return NotFound();
                if (DictVersion(entity) != request.Version) return await Replay() ?? Changed();

                var before = DictSnapshot(entity);
                var now = clock.UtcNow;
                entity.SoftDelete(now);
                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_WORD_DELETE", "DictionaryEntry", entity.Id, now,
                    new { request = signature, reason, word = entity.Word, before }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    // ==================== DAILY WORD / IDIOM SPOTLIGHT ====================

    [HttpGet("spotlight")]
    public async Task<IActionResult> ListSpotlight(string kind = "all", string? search = null,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (kind is not ("all" or "word" or "idiom")) return Invalid();

        var query = db.DailyWordIdioms.AsNoTracking();
        if (kind != "all") query = query.Where(d => d.IsIdiom == (kind == "idiom"));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(d => d.Expression.ToLower().Contains(term) || d.MeaningVi.ToLower().Contains(term));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderByDescending(d => d.FeatureDate).ThenBy(d => d.IsIdiom).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return Ok(new PagedResult<SpotlightRow>(rows.Select(ToSpotlightRow).ToList(), page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPost("spotlight")]
    public async Task<IActionResult> CreateSpotlight(SpotlightSaveRequest request, CancellationToken ct)
    {
        if (!NormalizeSpotlight(request, out var s)) return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { s.FeatureDate, s.IsIdiom, s.Expression, s.Ipa, s.MeaningVi, s.ExampleEn, s.ExampleVi, s.UsageTipVi, s.CefrLevel, s.Reason });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_SPOTLIGHT_CREATE" && audit.EntityType == "DailyWordIdiom" && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature && Guid.TryParse(audit.EntityId, out var existingId))
                {
                    var existing = await db.DailyWordIdioms.AsNoTracking().FirstOrDefaultAsync(x => x.Id == existingId, ct);
                    if (existing is not null) return Created($"/api/admin/library/spotlight/{existing.Id}", ToSpotlightRow(existing));
                }
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (await db.DailyWordIdioms.AsNoTracking().AnyAsync(x => x.FeatureDate == s.FeatureDate && x.IsIdiom == s.IsIdiom, ct))
                    return Problem(title: "LIBRARY_DATE_EXISTS", detail: "Ngày này đã có mục cùng loại. Hãy sửa mục hiện có hoặc chọn ngày khác.", statusCode: 409);

                var now = clock.UtcNow;
                var entity = new DailyWordIdiom
                {
                    FeatureDate = s.FeatureDate, IsIdiom = s.IsIdiom, Expression = s.Expression, Ipa = s.Ipa,
                    MeaningVi = s.MeaningVi, ExampleEn = s.ExampleEn, ExampleVi = s.ExampleVi,
                    UsageTipVi = s.UsageTipVi, CefrLevel = (CefrLevel)s.CefrLevel, CreatedAt = now, UpdatedAt = now
                };
                db.DailyWordIdioms.Add(entity);
                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_SPOTLIGHT_CREATE", "DailyWordIdiom", entity.Id, now,
                    new { request = signature, reason = s.Reason, expression = entity.Expression, after = SpotlightSnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return Created($"/api/admin/library/spotlight/{entity.Id}", ToSpotlightRow(entity));
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    [HttpPut("spotlight/{id:guid}")]
    public async Task<IActionResult> UpdateSpotlight(Guid id, SpotlightSaveRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.Version) || !NormalizeSpotlight(request, out var s)) return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { s.FeatureDate, s.IsIdiom, s.Expression, s.Ipa, s.MeaningVi, s.ExampleEn, s.ExampleVi, s.UsageTipVi, s.CefrLevel, s.Reason, request.Version });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_SPOTLIGHT_UPDATE" && audit.EntityType == "DailyWordIdiom" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature) return NoContent();
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await db.DailyWordIdioms.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null) return NotFound();
                if (SpotlightVersion(entity) != request.Version) return await Replay() ?? Changed();

                if ((entity.FeatureDate != s.FeatureDate || entity.IsIdiom != s.IsIdiom) &&
                    await db.DailyWordIdioms.AsNoTracking().AnyAsync(x => x.Id != id && x.FeatureDate == s.FeatureDate && x.IsIdiom == s.IsIdiom, ct))
                    return Problem(title: "LIBRARY_DATE_EXISTS", detail: "Ngày này đã có mục cùng loại. Hãy sửa mục hiện có hoặc chọn ngày khác.", statusCode: 409);

                var changed = entity.FeatureDate != s.FeatureDate || entity.IsIdiom != s.IsIdiom || entity.Expression != s.Expression ||
                    entity.Ipa != s.Ipa || entity.MeaningVi != s.MeaningVi || entity.ExampleEn != s.ExampleEn ||
                    entity.ExampleVi != s.ExampleVi || entity.UsageTipVi != s.UsageTipVi || (int)entity.CefrLevel != s.CefrLevel;
                if (!changed) return Unchanged();

                var before = SpotlightSnapshot(entity);
                var now = clock.UtcNow;
                entity.FeatureDate = s.FeatureDate;
                entity.IsIdiom = s.IsIdiom;
                entity.Expression = s.Expression;
                entity.Ipa = s.Ipa;
                entity.MeaningVi = s.MeaningVi;
                entity.ExampleEn = s.ExampleEn;
                entity.ExampleVi = s.ExampleVi;
                entity.UsageTipVi = s.UsageTipVi;
                entity.CefrLevel = (CefrLevel)s.CefrLevel;
                entity.MarkUpdated(now);

                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_SPOTLIGHT_UPDATE", "DailyWordIdiom", entity.Id, now,
                    new { request = signature, reason = s.Reason, expression = entity.Expression, before, after = SpotlightSnapshot(entity) }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    [HttpPost("spotlight/{id:guid}/delete")]
    public async Task<IActionResult> DeleteSpotlight(Guid id, DeleteRequest request, CancellationToken ct)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) || reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { id, reason, request.Version });

        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == request.IdempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == "LIBRARY_SPOTLIGHT_DELETE" && audit.EntityType == "DailyWordIdiom" &&
                audit.EntityId == id.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature) return NoContent();
            }
            return KeyReused();
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                var entity = await db.DailyWordIdioms.FirstOrDefaultAsync(x => x.Id == id, ct);
                if (entity is null) return NotFound();
                if (SpotlightVersion(entity) != request.Version) return await Replay() ?? Changed();

                var before = SpotlightSnapshot(entity);
                var now = clock.UtcNow;
                entity.SoftDelete(now);
                db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "LIBRARY_SPOTLIGHT_DELETE", "DailyWordIdiom", entity.Id, now,
                    new { request = signature, reason, expression = entity.Expression, before }));
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                return NoContent();
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    // ==================== HELPERS ====================

    private sealed record NormalizedStory(string Title, string Subtitle, int CefrLevel, string Topic, bool IsDialogue,
        int EstimatedMinutes, bool IsPublished, string LinesJson, string QuestionsJson, string Reason);

    private sealed record NormalizedDict(string Word, string Ipa, string PartOfSpeech, string MeaningVi,
        string? ExampleEn, string? ExampleVi, int CefrLevel, string Reason);

    private sealed record NormalizedSpotlight(DateOnly FeatureDate, bool IsIdiom, string Expression, string Ipa,
        string MeaningVi, string ExampleEn, string ExampleVi, string? UsageTipVi, int CefrLevel, string Reason);

    private static bool TryParseLevelFilter(string level, out CefrLevel? cefr)
    {
        cefr = null;
        if (level == "all") return true;
        if (int.TryParse(level, out var n) && n is >= 0 and <= 3) { cefr = (CefrLevel)n; return true; }
        return false;
    }

    private static bool NormalizeStory(StorySaveRequest r, out NormalizedStory result)
    {
        result = null!;
        var title = (r.Title ?? string.Empty).Trim();
        var subtitle = (r.Subtitle ?? string.Empty).Trim();
        var topic = (r.Topic ?? string.Empty).Trim();
        var reason = (r.Reason ?? string.Empty).Trim();
        if (r.IdempotencyKey == Guid.Empty || reason.Length is < 5 or > 300 || title.Length is < 2 or > 180 ||
            subtitle.Length > 300 || topic.Length is < 1 or > 100 || r.CefrLevel is < 0 or > 3 ||
            r.EstimatedMinutes is < 1 or > 120 || r.Lines is null || r.Questions is null ||
            r.Lines.Count > 200 || r.Questions.Count > 30 || (r.IsPublished && r.Lines.Count == 0))
            return false;

        var lines = new List<StoryLineDto>(r.Lines.Count);
        foreach (var l in r.Lines)
        {
            var speaker = (l.Speaker ?? string.Empty).Trim();
            var en = (l.TextEn ?? string.Empty).Trim();
            var vi = (l.TranslationVi ?? string.Empty).Trim();
            var audio = string.IsNullOrWhiteSpace(l.AudioUrl) ? null : l.AudioUrl.Trim();
            if (speaker.Length > 60 || en.Length is < 1 or > 600 || vi.Length is < 1 or > 600) return false;
            if (audio is not null && !audio.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) return false;
            lines.Add(new StoryLineDto(speaker, en, vi, audio));
        }

        var questions = new List<StoryQuestionDto>(r.Questions.Count);
        foreach (var q in r.Questions)
        {
            var prompt = (q.Prompt ?? string.Empty).Trim();
            var explanation = (q.ExplanationVi ?? string.Empty).Trim();
            var options = (q.Options ?? []).Select(o => (o ?? string.Empty).Trim()).Where(o => o.Length > 0).ToList();
            if (prompt.Length is < 2 or > 300 || explanation.Length > 400 || options.Count is < 2 or > 6 ||
                q.CorrectIndex < 0 || q.CorrectIndex >= options.Count)
                return false;
            questions.Add(new StoryQuestionDto(prompt, options, q.CorrectIndex, explanation));
        }

        result = new NormalizedStory(title, subtitle, r.CefrLevel, topic, r.IsDialogue, r.EstimatedMinutes, r.IsPublished,
            JsonSerializer.Serialize(lines), JsonSerializer.Serialize(questions), reason);
        return true;
    }

    private static bool NormalizeDict(DictionarySaveRequest r, out NormalizedDict result)
    {
        result = null!;
        var word = (r.Word ?? string.Empty).Trim().ToLowerInvariant();
        var ipa = (r.Ipa ?? string.Empty).Trim();
        var pos = (r.PartOfSpeech ?? string.Empty).Trim().ToLowerInvariant();
        var meaning = (r.MeaningVi ?? string.Empty).Trim();
        var exEn = string.IsNullOrWhiteSpace(r.ExampleEn) ? null : r.ExampleEn.Trim();
        var exVi = string.IsNullOrWhiteSpace(r.ExampleVi) ? null : r.ExampleVi.Trim();
        var reason = (r.Reason ?? string.Empty).Trim();
        if (r.IdempotencyKey == Guid.Empty || reason.Length is < 5 or > 300 || word.Length is < 1 or > 100 ||
            ipa.Length > 100 || pos.Length is < 1 or > 40 || meaning.Length is < 1 or > 300 ||
            (exEn?.Length > 400) || (exVi?.Length > 400) || r.CefrLevel is < 0 or > 3)
            return false;

        result = new NormalizedDict(word, ipa, pos, meaning, exEn, exVi, r.CefrLevel, reason);
        return true;
    }

    private static bool NormalizeSpotlight(SpotlightSaveRequest r, out NormalizedSpotlight result)
    {
        result = null!;
        var expr = (r.Expression ?? string.Empty).Trim();
        var ipa = (r.Ipa ?? string.Empty).Trim();
        var meaning = (r.MeaningVi ?? string.Empty).Trim();
        var exEn = (r.ExampleEn ?? string.Empty).Trim();
        var exVi = (r.ExampleVi ?? string.Empty).Trim();
        var tip = string.IsNullOrWhiteSpace(r.UsageTipVi) ? null : r.UsageTipVi.Trim();
        var reason = (r.Reason ?? string.Empty).Trim();
        if (r.IdempotencyKey == Guid.Empty || reason.Length is < 5 or > 300 || r.FeatureDate == default ||
            expr.Length is < 1 or > 160 || ipa.Length > 160 || meaning.Length is < 1 or > 300 ||
            exEn.Length is < 1 or > 400 || exVi.Length is < 1 or > 400 || (tip?.Length > 400) || r.CefrLevel is < 0 or > 3)
            return false;

        result = new NormalizedSpotlight(r.FeatureDate, r.IsIdiom, expr, ipa, meaning, exEn, exVi, tip, r.CefrLevel, reason);
        return true;
    }

    private static long EstimateBytes(string title, string subtitle, string linesJson, string questionsJson) =>
        Math.Max(2048L, Encoding.UTF8.GetByteCount(title) + Encoding.UTF8.GetByteCount(subtitle) +
            Encoding.UTF8.GetByteCount(linesJson) + Encoding.UTF8.GetByteCount(questionsJson) + 1024L);

    private static List<T> ParseList<T>(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return [];
        try { return JsonSerializer.Deserialize<List<T>>(json) ?? []; }
        catch { return []; }
    }

    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));

    private static object StorySnapshot(StoryReading s) => new
    {
        title = s.Title, subtitle = s.Subtitle, cefrLevel = (int)s.CefrLevel, topic = s.Topic,
        isDialogue = s.IsDialogue, estimatedMinutes = s.EstimatedMinutes, isPublished = s.IsPublished,
        linesCount = ParseList<StoryLineDto>(s.LinesJson).Count, questionsCount = ParseList<StoryQuestionDto>(s.QuestionsJson).Count
    };

    private static string StoryVersion(StoryReading s) => Hash(new
    {
        s.Id, s.Slug, s.Title, s.Subtitle, CefrLevel = (int)s.CefrLevel, s.Topic, s.IsDialogue,
        s.EstimatedMinutes, s.IsPublished, Lines = ParseList<StoryLineDto>(s.LinesJson),
        Questions = ParseList<StoryQuestionDto>(s.QuestionsJson), UpdatedUs = s.UpdatedAt.Ticks / 10
    });

    private static StoryRow ToStoryRow(StoryReading s) => new(
        s.Id, s.Slug, s.Title, s.Subtitle, (int)s.CefrLevel, s.Topic, s.IsDialogue, s.EstimatedMinutes, s.EstimatedBytes,
        s.IsPublished, ParseList<StoryLineDto>(s.LinesJson), ParseList<StoryQuestionDto>(s.QuestionsJson), s.UpdatedAt, StoryVersion(s));

    private static object DictSnapshot(DictionaryEntry d) => new
    {
        word = d.Word, ipa = d.Ipa, partOfSpeech = d.PartOfSpeech, meaningVi = d.MeaningVi,
        exampleEn = d.ExampleEn, exampleVi = d.ExampleVi, cefrLevel = (int)d.CefrLevel
    };

    private static string DictVersion(DictionaryEntry d) => Hash(new
    {
        d.Id, d.Word, d.Ipa, d.PartOfSpeech, d.MeaningVi, d.ExampleEn, d.ExampleVi, CefrLevel = (int)d.CefrLevel, d.IsDeleted, UpdatedUs = d.UpdatedAt.Ticks / 10
    });

    private static DictionaryRow ToDictRow(DictionaryEntry d) => new(
        d.Id, d.Word, d.Ipa, d.PartOfSpeech, d.MeaningVi, d.ExampleEn, d.ExampleVi, (int)d.CefrLevel, d.UpdatedAt, DictVersion(d));

    private static object SpotlightSnapshot(DailyWordIdiom d) => new
    {
        featureDate = d.FeatureDate.ToString("yyyy-MM-dd"), isIdiom = d.IsIdiom, expression = d.Expression,
        ipa = d.Ipa, meaningVi = d.MeaningVi, exampleEn = d.ExampleEn, exampleVi = d.ExampleVi,
        usageTipVi = d.UsageTipVi, cefrLevel = (int)d.CefrLevel
    };

    private static string SpotlightVersion(DailyWordIdiom d) => Hash(new
    {
        d.Id, d.FeatureDate, d.IsIdiom, d.Expression, d.Ipa, d.MeaningVi, d.ExampleEn, d.ExampleVi,
        d.UsageTipVi, CefrLevel = (int)d.CefrLevel, d.IsDeleted, UpdatedUs = d.UpdatedAt.Ticks / 10
    });

    private static SpotlightRow ToSpotlightRow(DailyWordIdiom d) => new(
        d.Id, d.FeatureDate, d.IsIdiom, d.Expression, d.Ipa, d.MeaningVi, d.ExampleEn, d.ExampleVi,
        d.UsageTipVi, (int)d.CefrLevel, d.UpdatedAt, SpotlightVersion(d));

    private AuditLog BuildAudit(Guid idempotencyKey, Guid actor, string action, string entityType, Guid entityId, DateTime now, object metadata) => new()
    {
        Id = idempotencyKey, ActorUserId = actor, Action = action, EntityType = entityType, EntityId = entityId.ToString(),
        CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
        MetadataJson = JsonSerializer.Serialize(metadata)
    };

    private static bool IsConflict(Exception ex) => ex is DbUpdateConcurrencyException ||
        ex is Npgsql.PostgresException { SqlState: "40001" or "40P01" } ||
        ex is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } ||
        ex is System.Data.Common.DbException { ErrorCode: 5 or 6 } ||
        ex is DbUpdateException update && (update.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true ||
            update.InnerException is System.Data.Common.DbException { ErrorCode: 5 or 6 });

    private IActionResult Invalid() => Problem(title: "INVALID_LIBRARY_CHANGE", detail: "Kiểm tra lại thông tin nội dung thư viện và lý do (5 đến 300 ký tự).", statusCode: 400);
    private IActionResult Unchanged() => Problem(title: "LIBRARY_UNCHANGED", detail: "Không có thay đổi nào cần lưu.", statusCode: 400);
    private IActionResult Changed() => Problem(title: "LIBRARY_CHANGED", detail: "Mục này vừa được thay đổi ở nơi khác. Tải lại trang trước khi lưu.", statusCode: 409);
    private IActionResult KeyReused() => Problem(title: "LIBRARY_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: 409);
}
