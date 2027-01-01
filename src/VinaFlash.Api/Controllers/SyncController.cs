using VinaFlash.Api.Extensions;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Interfaces;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace VinaFlash.Api.Controllers;

/// <summary>
/// Endpoint đồng bộ offline-first (Pull/Push) theo mốc UpdatedAt (UTC).
/// Chiến lược xử lý xung đột: Last-Write-Wins (LWW) dựa trên UpdatedAt;
/// ReviewLog và LessonAttempt là dữ liệu bất biến (append-only / idempotent theo Id).
/// </summary>
[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class SyncController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IDateTimeProvider _clock;
    private readonly ILessonProgressService _progressService;
    private readonly IEconomyService _economyService;
    private readonly IStreakService _streakService;

    public SyncController(
        AppDbContext dbContext,
        IDateTimeProvider clock,
        ILessonProgressService progressService,
        IEconomyService economyService,
        IStreakService streakService)
    {
        _dbContext = dbContext;
        _clock = clock;
        _progressService = progressService;
        _economyService = economyService;
        _streakService = streakService;
    }

    [HttpGet("pull")]
    [ProducesResponseType(typeof(SyncPullResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Pull([FromQuery] DateTime? sinceUtc, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var serverNow = _clock.UtcNow;
        DateTime? threshold = sinceUtc?.ToUniversalTime();

        // Bắt buộc IgnoreQueryFilters() để trả về cả bản ghi đã Soft Delete (IsDeleted = true)
        var decksQuery = _dbContext.Decks
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(d => d.UserId == userId);

        if (threshold.HasValue)
        {
            decksQuery = decksQuery.Where(d => d.UpdatedAt > threshold.Value);
        }

        var decks = await decksQuery
            .OrderBy(d => d.UpdatedAt)
            .Select(d => new SyncDeckDto(
                d.Id, d.Name, d.Description, d.DailyNewCardLimit, d.CreatedAt, d.UpdatedAt, d.IsDeleted))
            .ToListAsync(ct);

        var cardsQuery = _dbContext.Cards
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(c => c.Deck != null && c.Deck.UserId == userId);

        if (threshold.HasValue)
        {
            cardsQuery = cardsQuery.Where(c => c.UpdatedAt > threshold.Value);
        }

        var cards = await cardsQuery
            .OrderBy(c => c.UpdatedAt)
            .Select(c => new SyncCardDto(
                c.Id, c.DeckId, c.FrontText, c.BackText, c.Phonetic, c.ExampleSentence, c.Notes,
                c.RepetitionCount, c.IntervalDays, c.EaseFactor, c.NextReviewAt, c.LastReviewedAt,
                c.CreatedAt, c.UpdatedAt, c.IsDeleted))
            .ToListAsync(ct);

        var logsQuery = _dbContext.ReviewLogs
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => l.UserId == userId);

        if (threshold.HasValue)
        {
            logsQuery = logsQuery.Where(l => l.UpdatedAt > threshold.Value);
        }

        var logs = await logsQuery
            .OrderBy(l => l.UpdatedAt)
            .Select(l => new SyncReviewLogDto(
                l.Id, l.CardId, l.Rating, l.PreviousIntervalDays, l.NewIntervalDays,
                l.NewEaseFactor, l.ReviewedAt, l.CreatedAt, l.UpdatedAt, l.IsDeleted))
            .ToListAsync(ct);

        var attemptsQuery = _dbContext.LessonAttempts
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(a => a.UserId == userId);

        if (threshold.HasValue)
        {
            attemptsQuery = attemptsQuery.Where(a => a.UpdatedAt > threshold.Value);
        }

        var lessonAttempts = await attemptsQuery
            .OrderBy(a => a.UpdatedAt)
            .Select(a => new SyncLessonAttemptDto(
                a.Id, a.LessonId, a.TotalQuestions, a.CorrectCount, a.WrongCount,
                a.DurationSeconds, a.XpAwarded, a.IsPassed, a.CompletedAt,
                a.CreatedAt, a.UpdatedAt, a.IsDeleted))
            .ToListAsync(ct);

        var skipsQuery = _dbContext.PlacementSkips.IgnoreQueryFilters().AsNoTracking().Where(s => s.UserId == userId);
        if (threshold.HasValue)
        {
            skipsQuery = skipsQuery.Where(s => s.UpdatedAt > threshold.Value);
        }

        // Đi chung đường với lượt học để app cũ vẫn mở được bài; bỏ lựa chọn thì IsPassed = false để app cũ khóa lại
        lessonAttempts.AddRange(await skipsQuery
            .Select(s => new SyncLessonAttemptDto(
                s.Id, s.LessonId, 1, s.IsDeleted ? 0 : 1, s.IsDeleted ? 1 : 0, 30, 0, !s.IsDeleted,
                s.CreatedAt, s.CreatedAt, s.UpdatedAt, s.IsDeleted, 0, LessonAttemptSource.Placement))
            .ToListAsync(ct));

        // Gửi chuỗi còn hiệu lực để APK cũ (hiển thị thẳng số này) không khoe chuỗi đã đứt
        var statsEntity = await _dbContext.UserProfileStats
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.UserId == userId, ct);
        var stats = statsEntity is null
            ? null
            : new SyncUserProfileStatsDto(
                statsEntity.TotalXp,
                await _streakService.GetEffectiveAsync(statsEntity, ct),
                statsEntity.LongestStreak,
                statsEntity.DailyGoalXp,
                statsEntity.TimeZoneId,
                statsEntity.LastStudyDateLocal,
                statsEntity.HeartsCurrent,
                statsEntity.UpdatedAt,
                StreakFreezeCount: await _economyService.GetStreakFreezeCountAsync(userId, ct));

        var wallet = await _economyService.GetWalletAsync(userId, ct);

        return Ok(new SyncPullResponse(serverNow, decks, cards, logs, lessonAttempts, stats, wallet));
    }

    [HttpPost("push")]
    [ProducesResponseType(typeof(SyncPushResponse), StatusCodes.Status200OK)]
    public async Task<IActionResult> Push([FromBody] SyncPushRequest request, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var serverNow = _clock.UtcNow;

        int decksUpserted = 0;
        int cardsUpserted = 0;
        int logsInserted = 0;
        int conflictsResolvedByServer = 0;

        // 1. Upsert Decks (LWW theo UpdatedAt)
        var ownedDeckIds = (await _dbContext.Decks
            .IgnoreQueryFilters()
            .Where(d => d.UserId == userId)
            .Select(d => d.Id)
            .ToListAsync(ct)).ToHashSet();

        foreach (var incoming in request.Decks ?? [])
        {
            // Chặn đồng hồ client chạy trước tương lai ghi đè bản mới hơn trên máy chủ (kể cả bản admin vừa sửa/khôi phục)
            var incomingUpdated = incoming.UpdatedAt.ToUniversalTime();
            if (incomingUpdated > serverNow) incomingUpdated = serverNow;

            var existing = await _dbContext.Decks
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(d => d.Id == incoming.Id, ct);

            if (existing is null)
            {
                var newDeck = new Deck
                {
                    Id = incoming.Id,
                    UserId = userId,
                    Name = incoming.Name.Trim(),
                    Description = incoming.Description,
                    DailyNewCardLimit = Math.Clamp(incoming.DailyNewCardLimit, 1, 200),
                    CreatedAt = incoming.CreatedAt.ToUniversalTime(),
                    UpdatedAt = incomingUpdated,
                    IsDeleted = incoming.IsDeleted
                };
                _dbContext.Decks.Add(newDeck);
                ownedDeckIds.Add(newDeck.Id);
                decksUpserted++;
            }
            else if (existing.UserId != userId)
            {
                // Chống IDOR: không cho phép ghi đè bộ thẻ của user khác
                conflictsResolvedByServer++;
            }
            else if (incomingUpdated > existing.UpdatedAt)
            {
                existing.Name = incoming.Name.Trim();
                existing.Description = incoming.Description;
                existing.DailyNewCardLimit = Math.Clamp(incoming.DailyNewCardLimit, 1, 200);
                existing.UpdatedAt = incomingUpdated;
                existing.IsDeleted = incoming.IsDeleted;
                decksUpserted++;
            }
            else
            {
                conflictsResolvedByServer++;
            }
        }

        // Lưu Decks trước để thỏa khóa ngoại DeckId của Cards
        if (decksUpserted > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        // 2. Upsert Cards (LWW theo UpdatedAt)
        var ownedCardIds = (await _dbContext.Cards
            .IgnoreQueryFilters()
            .Where(c => ownedDeckIds.Contains(c.DeckId))
            .Select(c => c.Id)
            .ToListAsync(ct)).ToHashSet();

        foreach (var incoming in request.Cards ?? [])
        {
            if (!ownedDeckIds.Contains(incoming.DeckId))
            {
                conflictsResolvedByServer++;
                continue;
            }

            var incomingUpdated = incoming.UpdatedAt.ToUniversalTime();
            if (incomingUpdated > serverNow) incomingUpdated = serverNow;

            var existing = await _dbContext.Cards
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(c => c.Id == incoming.Id, ct);

            if (existing is null)
            {
                var newCard = new Card
                {
                    Id = incoming.Id,
                    DeckId = incoming.DeckId,
                    FrontText = incoming.FrontText.Trim(),
                    BackText = incoming.BackText.Trim(),
                    Phonetic = incoming.Phonetic,
                    ExampleSentence = incoming.ExampleSentence,
                    Notes = incoming.Notes,
                    RepetitionCount = Math.Max(0, incoming.RepetitionCount),
                    IntervalDays = Math.Max(0, incoming.IntervalDays),
                    EaseFactor = Math.Max(Card.MinEaseFactor, incoming.EaseFactor),
                    NextReviewAt = incoming.NextReviewAt?.ToUniversalTime(),
                    LastReviewedAt = incoming.LastReviewedAt?.ToUniversalTime(),
                    CreatedAt = incoming.CreatedAt.ToUniversalTime(),
                    UpdatedAt = incomingUpdated,
                    IsDeleted = incoming.IsDeleted
                };
                _dbContext.Cards.Add(newCard);
                ownedCardIds.Add(newCard.Id);
                cardsUpserted++;
            }
            else if (!ownedDeckIds.Contains(existing.DeckId))
            {
                conflictsResolvedByServer++;
            }
            else if (incomingUpdated > existing.UpdatedAt)
            {
                existing.DeckId = incoming.DeckId;
                existing.FrontText = incoming.FrontText.Trim();
                existing.BackText = incoming.BackText.Trim();
                existing.Phonetic = incoming.Phonetic;
                existing.ExampleSentence = incoming.ExampleSentence;
                existing.Notes = incoming.Notes;
                existing.RepetitionCount = Math.Max(0, incoming.RepetitionCount);
                existing.IntervalDays = Math.Max(0, incoming.IntervalDays);
                existing.EaseFactor = Math.Max(Card.MinEaseFactor, incoming.EaseFactor);
                existing.NextReviewAt = incoming.NextReviewAt?.ToUniversalTime();
                existing.LastReviewedAt = incoming.LastReviewedAt?.ToUniversalTime();
                existing.UpdatedAt = incomingUpdated;
                existing.IsDeleted = incoming.IsDeleted;
                cardsUpserted++;
            }
            else
            {
                conflictsResolvedByServer++;
            }
        }

        if (cardsUpserted > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        // 3. Append-only ReviewLogs (bỏ qua nếu Id đã tồn tại)
        foreach (var incoming in request.ReviewLogs ?? [])
        {
            if (!ownedCardIds.Contains(incoming.CardId))
            {
                continue;
            }

            bool exists = await _dbContext.ReviewLogs
                .IgnoreQueryFilters()
                .AnyAsync(l => l.Id == incoming.Id, ct);

            if (!exists)
            {
                _dbContext.ReviewLogs.Add(new ReviewLog
                {
                    Id = incoming.Id,
                    CardId = incoming.CardId,
                    UserId = userId,
                    Rating = incoming.Rating,
                    PreviousIntervalDays = incoming.PreviousIntervalDays,
                    NewIntervalDays = incoming.NewIntervalDays,
                    NewEaseFactor = incoming.NewEaseFactor,
                    ReviewedAt = incoming.ReviewedAt.ToUniversalTime(),
                    CreatedAt = incoming.CreatedAt.ToUniversalTime(),
                    UpdatedAt = incoming.UpdatedAt.ToUniversalTime(),
                    IsDeleted = incoming.IsDeleted
                });
                logsInserted++;
            }
        }

        if (logsInserted > 0)
        {
            await _dbContext.SaveChangesAsync(ct);
        }

        // 4. Đồng bộ LessonAttempts qua ILessonProgressService (idempotent + server tự tính XP chống gian lận)
        int attemptsInserted = 0;
        var rejectedAttempts = new List<Guid>();
        // Theo thứ tự học để chuỗi ngày cộng đúng
        foreach (var incoming in (request.LessonAttempts ?? []).OrderBy(a => a.CompletedAt))
        {
            var submitResult = await _progressService.SubmitAttemptAsync(
                userId,
                new SubmitLessonAttemptRequest(
                    AttemptId: incoming.Id,
                    LessonId: incoming.LessonId,
                    TotalQuestions: incoming.TotalQuestions,
                    CorrectCount: incoming.CorrectCount,
                    WrongCount: incoming.WrongCount,
                    DurationSeconds: Math.Max(3, incoming.DurationSeconds),
                    CompletedAtUtc: incoming.CompletedAt,
                    SpokenCount: incoming.SpokenCount,
                    EnergyWon: incoming.EnergyWon,
                    MissedExerciseIds: incoming.MissedExerciseIds),
                ct);

            if (!submitResult.IsSuccess)
            {
                rejectedAttempts.Add(incoming.Id);
            }

            if (submitResult.IsSuccess && submitResult.Value is { IsDuplicate: false })
            {
                attemptsInserted++;
            }
        }

        return Ok(new SyncPushResponse(
            ServerTimestampUtc: serverNow,
            DecksUpserted: decksUpserted,
            CardsUpserted: cardsUpserted,
            ReviewLogsInserted: logsInserted,
            ConflictsResolvedByServer: conflictsResolvedByServer,
            LessonAttemptsInserted: attemptsInserted,
            RejectedAttemptIds: rejectedAttempts));
    }
}
