using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Api.Extensions;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Api.Controllers.Admin;

[ApiController]
[Authorize(Roles = AppRoles.Admin)]
[Route("api/admin/users/{id:guid}/profile/decks")]
public sealed class AdminSyncDataController(AppDbContext db, IDateTimeProvider clock) : ControllerBase
{
    public sealed record DeckRow(Guid Id, string Name, string? Description, int DailyNewCardLimit,
        int ActiveCardCount, int DeletedCardCount, bool IsDeleted, DateTime CreatedAt, DateTime UpdatedAt, string Version);

    public sealed record SyncOverview(int ActiveDeckCount, int DeletedDeckCount, int ActiveCardCount, int DeletedCardCount,
        int ReviewLogCount, DateTime? LatestSyncAtUtc, PagedResult<DeckRow> Decks);

    public sealed record CardRow(Guid Id, Guid DeckId, string FrontText, string BackText, string? Phonetic,
        string? ExampleSentence, string? Notes, int RepetitionCount, int IntervalDays, double EaseFactor,
        DateTime? NextReviewAt, DateTime? LastReviewedAt, bool IsDeleted, DateTime UpdatedAt, string Version);

    public sealed record UpdateDeckRequest(string Name, string? Description, int DailyNewCardLimit,
        string Reason, Guid IdempotencyKey, string Version);

    public sealed record DeckStateRequest(bool IsDeleted, bool RestoreCards, string Reason, Guid IdempotencyKey, string Version);

    public sealed record UpdateCardRequest(string FrontText, string BackText, string? Phonetic,
        string? ExampleSentence, string? Notes, string Reason, Guid IdempotencyKey, string Version);

    public sealed record CardStateRequest(bool IsDeleted, string Reason, Guid IdempotencyKey, string Version);

    [HttpGet]
    public async Task<IActionResult> ListDecks(Guid id, string status = "all", string? search = null,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (status is not ("all" or "active" or "deleted")) return Invalid();
        if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == id, ct)) return NotFound();

        var allDecks = db.Decks.IgnoreQueryFilters().AsNoTracking().Where(d => d.UserId == id);
        var deckIds = await allDecks.Select(d => d.Id).ToListAsync(ct);

        var activeDeckCount = await allDecks.CountAsync(d => !d.IsDeleted, ct);
        var deletedDeckCount = await allDecks.CountAsync(d => d.IsDeleted, ct);
        var allCards = db.Cards.IgnoreQueryFilters().AsNoTracking().Where(c => deckIds.Contains(c.DeckId));
        var activeCardCount = deckIds.Count == 0 ? 0 : await allCards.CountAsync(c => !c.IsDeleted, ct);
        var deletedCardCount = deckIds.Count == 0 ? 0 : await allCards.CountAsync(c => c.IsDeleted, ct);
        var reviewLogCount = await db.ReviewLogs.IgnoreQueryFilters().AsNoTracking().CountAsync(r => r.UserId == id, ct);

        DateTime? latestDeck = await allDecks.OrderByDescending(d => d.UpdatedAt).Select(d => (DateTime?)d.UpdatedAt).FirstOrDefaultAsync(ct);
        DateTime? latestCard = deckIds.Count == 0 ? null : await allCards.OrderByDescending(c => c.UpdatedAt).Select(c => (DateTime?)c.UpdatedAt).FirstOrDefaultAsync(ct);
        DateTime? latestLog = await db.ReviewLogs.IgnoreQueryFilters().AsNoTracking().Where(r => r.UserId == id)
            .OrderByDescending(r => r.UpdatedAt).Select(r => (DateTime?)r.UpdatedAt).FirstOrDefaultAsync(ct);
        var latestSync = new[] { latestDeck, latestCard, latestLog }.Where(x => x.HasValue).Select(x => x!.Value).DefaultIfEmpty().Max();
        DateTime? latestSyncOrNull = latestDeck.HasValue || latestCard.HasValue || latestLog.HasValue ? latestSync : null;

        var filtered = allDecks;
        if (status != "all") filtered = filtered.Where(d => d.IsDeleted == (status == "deleted"));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            filtered = filtered.Where(d => d.Name.ToLower().Contains(term) || (d.Description != null && d.Description.ToLower().Contains(term)));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await filtered.CountAsync(ct);
        var pageDecks = await filtered.OrderBy(d => d.IsDeleted).ThenByDescending(d => d.UpdatedAt).ThenBy(d => d.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var pageDeckIds = pageDecks.Select(d => d.Id).ToList();
        var cardCounts = pageDeckIds.Count == 0
            ? new Dictionary<Guid, (int Active, int Deleted)>()
            : (await db.Cards.IgnoreQueryFilters().AsNoTracking()
                .Where(c => pageDeckIds.Contains(c.DeckId))
                .GroupBy(c => c.DeckId)
                .Select(g => new { g.Key, Active = g.Count(c => !c.IsDeleted), Deleted = g.Count(c => c.IsDeleted) })
                .ToListAsync(ct))
                .ToDictionary(x => x.Key, x => (x.Active, x.Deleted));

        var items = pageDecks.Select(d =>
        {
            var (active, deleted) = cardCounts.GetValueOrDefault(d.Id);
            return new DeckRow(d.Id, d.Name, d.Description, d.DailyNewCardLimit, active, deleted, d.IsDeleted, d.CreatedAt, d.UpdatedAt, DeckVersion(d));
        }).ToList();

        return Ok(new SyncOverview(activeDeckCount, deletedDeckCount, activeCardCount, deletedCardCount, reviewLogCount,
            latestSyncOrNull, new PagedResult<DeckRow>(items, page, pageSize, total, (int)Math.Ceiling((double)total / pageSize))));
    }

    [HttpGet("{deckId:guid}/cards")]
    public async Task<IActionResult> ListCards(Guid id, Guid deckId, string status = "all", string? search = null,
        int page = 1, int pageSize = 20, CancellationToken ct = default)
    {
        if (status is not ("all" or "active" or "deleted")) return Invalid();
        if (!await db.Decks.IgnoreQueryFilters().AsNoTracking().AnyAsync(d => d.Id == deckId && d.UserId == id, ct))
            return NotFound();

        var query = db.Cards.IgnoreQueryFilters().AsNoTracking().Where(c => c.DeckId == deckId);
        if (status != "all") query = query.Where(c => c.IsDeleted == (status == "deleted"));
        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim().ToLowerInvariant();
            query = query.Where(c => c.FrontText.ToLower().Contains(term) || c.BackText.ToLower().Contains(term));
        }

        pageSize = Math.Clamp(pageSize, 1, 100);
        page = Math.Clamp(page, 1, int.MaxValue / pageSize);
        var total = await query.CountAsync(ct);
        var rows = await query.OrderBy(c => c.IsDeleted).ThenByDescending(c => c.UpdatedAt).ThenBy(c => c.Id)
            .Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct);

        var items = rows.Select(c => new CardRow(c.Id, c.DeckId, c.FrontText, c.BackText, c.Phonetic, c.ExampleSentence, c.Notes,
            c.RepetitionCount, c.IntervalDays, c.EaseFactor, c.NextReviewAt, c.LastReviewedAt, c.IsDeleted, c.UpdatedAt, CardVersion(c))).ToList();
        return Ok(new PagedResult<CardRow>(items, page, pageSize, total, (int)Math.Ceiling((double)total / pageSize)));
    }

    [HttpPut("{deckId:guid}")]
    public async Task<IActionResult> UpdateDeck(Guid id, Guid deckId, UpdateDeckRequest request, CancellationToken ct)
    {
        var name = (request.Name ?? string.Empty).Trim();
        var description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) ||
            name.Length is < 1 or > 100 || (description?.Length > 500) ||
            request.DailyNewCardLimit is < 1 or > 200 || reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { deckId, name, description, request.DailyNewCardLimit, reason, request.Version });
        return await ExecuteMutation(id, request.IdempotencyKey, actor, "USER_DECK_UPDATE", signature, async now =>
        {
            var deck = await db.Decks.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == deckId && d.UserId == id, ct);
            if (deck is null) return NotFound();
            if (DeckVersion(deck) != request.Version) return Changed();

            var changed = deck.Name != name || deck.Description != description || deck.DailyNewCardLimit != request.DailyNewCardLimit;
            if (!changed) return Unchanged();

            var before = DeckSnapshot(deck);
            deck.Name = name;
            deck.Description = description;
            deck.DailyNewCardLimit = request.DailyNewCardLimit;
            deck.UpdatedAt = NextSyncStamp(deck.UpdatedAt, now);

            db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "USER_DECK_UPDATE", id, now,
                new { request = signature, reason, deckId, before, after = DeckSnapshot(deck) }));
            await db.SaveChangesAsync(ct);
            return NoContent();
        }, ct);
    }

    [HttpPost("{deckId:guid}/state")]
    public async Task<IActionResult> SetDeckState(Guid id, Guid deckId, DeckStateRequest request, CancellationToken ct)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) || reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var action = request.IsDeleted ? "USER_DECK_DELETE" : "USER_DECK_RESTORE";
        var signature = JsonSerializer.Serialize(new { deckId, request.IsDeleted, request.RestoreCards, reason, request.Version });

        return await ExecuteMutation(id, request.IdempotencyKey, actor, action, signature, async now =>
        {
            var deck = await db.Decks.IgnoreQueryFilters().FirstOrDefaultAsync(d => d.Id == deckId && d.UserId == id, ct);
            if (deck is null) return NotFound();
            if (DeckVersion(deck) != request.Version) return Changed();

            var cardsToRestore = !request.IsDeleted && request.RestoreCards
                ? await db.Cards.IgnoreQueryFilters().Where(c => c.DeckId == deckId && c.IsDeleted).ToListAsync(ct)
                : [];
            if (deck.IsDeleted == request.IsDeleted && cardsToRestore.Count == 0) return Unchanged();

            var before = DeckSnapshot(deck);
            deck.IsDeleted = request.IsDeleted;
            deck.UpdatedAt = NextSyncStamp(deck.UpdatedAt, now);

            foreach (var card in cardsToRestore)
            {
                card.IsDeleted = false;
                card.UpdatedAt = NextSyncStamp(card.UpdatedAt, now);
            }

            db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, action, id, now,
                new { request = signature, reason, deckId, name = deck.Name, restoredCards = cardsToRestore.Count, before, after = DeckSnapshot(deck) }));
            await db.SaveChangesAsync(ct);
            return NoContent();
        }, ct);
    }

    [HttpPut("{deckId:guid}/cards/{cardId:guid}")]
    public async Task<IActionResult> UpdateCard(Guid id, Guid deckId, Guid cardId, UpdateCardRequest request, CancellationToken ct)
    {
        var front = (request.FrontText ?? string.Empty).Trim();
        var back = (request.BackText ?? string.Empty).Trim();
        var phonetic = string.IsNullOrWhiteSpace(request.Phonetic) ? null : request.Phonetic.Trim();
        var example = string.IsNullOrWhiteSpace(request.ExampleSentence) ? null : request.ExampleSentence.Trim();
        var notes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        var reason = (request.Reason ?? string.Empty).Trim();

        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) ||
            front.Length is < 1 or > 200 || back.Length is < 1 or > 500 ||
            (phonetic?.Length > 100) || (example?.Length > 500) || (notes?.Length > 1000) ||
            reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var signature = JsonSerializer.Serialize(new { deckId, cardId, front, back, phonetic, example, notes, reason, request.Version });

        return await ExecuteMutation(id, request.IdempotencyKey, actor, "USER_CARD_UPDATE", signature, async now =>
        {
            if (!await db.Decks.IgnoreQueryFilters().AsNoTracking().AnyAsync(d => d.Id == deckId && d.UserId == id, ct))
                return NotFound();
            var card = await db.Cards.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == cardId && c.DeckId == deckId, ct);
            if (card is null) return NotFound();
            if (CardVersion(card) != request.Version) return Changed();

            var changed = card.FrontText != front || card.BackText != back || card.Phonetic != phonetic ||
                card.ExampleSentence != example || card.Notes != notes;
            if (!changed) return Unchanged();

            var before = CardSnapshot(card);
            card.FrontText = front;
            card.BackText = back;
            card.Phonetic = phonetic;
            card.ExampleSentence = example;
            card.Notes = notes;
            card.UpdatedAt = NextSyncStamp(card.UpdatedAt, now);

            db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, "USER_CARD_UPDATE", id, now,
                new { request = signature, reason, deckId, cardId, before, after = CardSnapshot(card) }));
            await db.SaveChangesAsync(ct);
            return NoContent();
        }, ct);
    }

    [HttpPost("{deckId:guid}/cards/{cardId:guid}/state")]
    public async Task<IActionResult> SetCardState(Guid id, Guid deckId, Guid cardId, CardStateRequest request, CancellationToken ct)
    {
        var reason = (request.Reason ?? string.Empty).Trim();
        if (request.IdempotencyKey == Guid.Empty || string.IsNullOrWhiteSpace(request.Version) || reason.Length is < 5 or > 300)
            return Invalid();

        var actor = User.GetUserId();
        var action = request.IsDeleted ? "USER_CARD_DELETE" : "USER_CARD_RESTORE";
        var signature = JsonSerializer.Serialize(new { deckId, cardId, request.IsDeleted, reason, request.Version });

        return await ExecuteMutation(id, request.IdempotencyKey, actor, action, signature, async now =>
        {
            var deck = await db.Decks.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(d => d.Id == deckId && d.UserId == id, ct);
            if (deck is null) return NotFound();
            var card = await db.Cards.IgnoreQueryFilters().FirstOrDefaultAsync(c => c.Id == cardId && c.DeckId == deckId, ct);
            if (card is null) return NotFound();
            if (CardVersion(card) != request.Version) return Changed();
            if (card.IsDeleted == request.IsDeleted) return Unchanged();

            if (!request.IsDeleted && deck.IsDeleted)
                return Problem(title: "SYNC_DECK_DELETED", detail: "Bộ thẻ chứa thẻ này đang bị xóa. Hãy khôi phục bộ thẻ trước.", statusCode: 409);

            var before = CardSnapshot(card);
            card.IsDeleted = request.IsDeleted;
            card.UpdatedAt = NextSyncStamp(card.UpdatedAt, now);

            db.AuditLogs.Add(BuildAudit(request.IdempotencyKey, actor, action, id, now,
                new { request = signature, reason, deckId, cardId, frontText = card.FrontText, before, after = CardSnapshot(card) }));
            await db.SaveChangesAsync(ct);
            return NoContent();
        }, ct);
    }

    // ==================== HELPERS ====================

    private async Task<IActionResult> ExecuteMutation(
        Guid userId, Guid idempotencyKey, Guid actor, string action, string signature,
        Func<DateTime, Task<IActionResult>> work, CancellationToken ct)
    {
        async Task<IActionResult?> Replay()
        {
            var audit = await db.AuditLogs.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.Id == idempotencyKey, ct);
            if (audit is null) return null;
            if (audit.ActorUserId == actor && audit.Action == action && audit.EntityType == "User" &&
                audit.EntityId == userId.ToString() && audit.MetadataJson is not null)
            {
                using var json = JsonDocument.Parse(audit.MetadataJson);
                if (json.RootElement.TryGetProperty("request", out var orig) && orig.GetString() == signature)
                    return NoContent();
            }
            return Problem(title: "SYNC_KEY_REUSED", detail: "Khóa chống gửi trùng đã được dùng cho một thao tác khác.", statusCode: 409);
        }

        return await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            if (await Replay() is { } replay) return replay;
            try
            {
                await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
                if (!await db.Users.AsNoTracking().AnyAsync(u => u.Id == userId, ct)) return NotFound();
                if (await db.UserPrivacyCompliances.AsNoTracking().AnyAsync(p => p.UserId == userId && p.AnonymizedAtUtc != null, ct))
                    return Problem(title: "SYNC_USER_ANONYMIZED", detail: "Tài khoản này đã ẩn danh nên không thể sửa dữ liệu đồng bộ.", statusCode: 409);

                var res = await work(clock.UtcNow);
                if (res is NoContentResult) await tx.CommitAsync(ct);
                return res;
            }
            catch (Exception ex) when (IsConflict(ex))
            {
                db.ChangeTracker.Clear();
                return await Replay() ?? Changed();
            }
        });
    }

    /// <summary>Đảm bảo UpdatedAt luôn tăng nghiêm ngặt (>= giờ máy chủ và > mốc cũ ít nhất 1 microsecond) để client luôn kéo về và không bị bản cũ ghi đè.</summary>
    private static DateTime NextSyncStamp(DateTime currentUpdatedAt, DateTime serverNow)
    {
        var currentUtc = DateTime.SpecifyKind(currentUpdatedAt, DateTimeKind.Utc);
        var minNext = currentUtc.AddTicks(10);
        return serverNow > minNext ? serverNow : minNext;
    }

    private static string Hash(object value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value))));

    private static object DeckSnapshot(Deck d) => new { name = d.Name, description = d.Description, dailyNewCardLimit = d.DailyNewCardLimit, isDeleted = d.IsDeleted };
    private static string DeckVersion(Deck d) => Hash(new { d.Id, d.Name, d.Description, d.DailyNewCardLimit, d.IsDeleted, UpdatedUs = d.UpdatedAt.Ticks / 10 });

    private static object CardSnapshot(Card c) => new { frontText = c.FrontText, backText = c.BackText, phonetic = c.Phonetic, exampleSentence = c.ExampleSentence, notes = c.Notes, isDeleted = c.IsDeleted };
    private static string CardVersion(Card c) => Hash(new { c.Id, c.DeckId, c.FrontText, c.BackText, c.Phonetic, c.ExampleSentence, c.Notes, c.IsDeleted, UpdatedUs = c.UpdatedAt.Ticks / 10 });

    private AuditLog BuildAudit(Guid idempotencyKey, Guid actor, string action, Guid userId, DateTime now, object metadata) => new()
    {
        Id = idempotencyKey, ActorUserId = actor, Action = action, EntityType = "User", EntityId = userId.ToString(),
        CreatedAt = now, UpdatedAt = now, IpAddress = HttpContext.Connection.RemoteIpAddress?.ToString(),
        MetadataJson = JsonSerializer.Serialize(metadata)
    };

    private static bool IsConflict(Exception ex) => ex is DbUpdateConcurrencyException ||
        ex is Npgsql.PostgresException { SqlState: "40001" or "40P01" } ||
        ex is DbUpdateException { InnerException: Npgsql.PostgresException { SqlState: "23505" } } ||
        ex is System.Data.Common.DbException { ErrorCode: 5 or 6 } ||
        ex is DbUpdateException update && (update.InnerException?.Message.Contains("UNIQUE constraint failed:", StringComparison.Ordinal) == true ||
            update.InnerException is System.Data.Common.DbException { ErrorCode: 5 or 6 });

    private IActionResult Invalid() => Problem(title: "INVALID_SYNC_CHANGE", detail: "Kiểm tra lại thông tin bộ thẻ/thẻ và lý do (5 đến 300 ký tự).", statusCode: 400);
    private IActionResult Unchanged() => Problem(title: "SYNC_DATA_UNCHANGED", detail: "Không có thay đổi nào cần lưu.", statusCode: 400);
    private IActionResult Changed() => Problem(title: "SYNC_DATA_CHANGED", detail: "Dữ liệu đồng bộ vừa thay đổi. Tải lại trước khi lưu.", statusCode: 409);
}
