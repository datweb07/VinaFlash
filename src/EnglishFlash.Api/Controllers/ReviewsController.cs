using EnglishFlash.Api.Extensions;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Enums;
using EnglishFlash.Infrastructure.Server.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnglishFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class ReviewsController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly ISm2Scheduler _sm2Scheduler;
    private readonly IReviewQueueService _reviewQueueService;
    private readonly IDateTimeProvider _clock;

    public ReviewsController(
        AppDbContext dbContext,
        ISm2Scheduler sm2Scheduler,
        IReviewQueueService reviewQueueService,
        IDateTimeProvider clock)
    {
        _dbContext = dbContext;
        _sm2Scheduler = sm2Scheduler;
        _reviewQueueService = reviewQueueService;
        _clock = clock;
    }

    [HttpGet("queue/{deckId:guid}")]
    [ProducesResponseType(typeof(IReadOnlyList<CardDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetDailyQueue(Guid deckId, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var deck = await _dbContext.Decks
            .AsNoTracking()
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.Id == deckId && d.UserId == userId, ct);

        if (deck is null)
        {
            return NotFound();
        }

        var now = _clock.UtcNow;
        var startOfDay = new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Utc);
        var endOfDay = startOfDay.AddDays(1);

        var deckCardIds = deck.Cards.Select(c => c.Id).ToList();
        int newReviewedToday = await _dbContext.ReviewLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId
                        && deckCardIds.Contains(l.CardId)
                        && l.ReviewedAt >= startOfDay
                        && l.ReviewedAt < endOfDay
                        && l.PreviousIntervalDays == 0)
            .Select(l => l.CardId)
            .Distinct()
            .CountAsync(ct);

        var queue = _reviewQueueService.BuildDailyQueue(
            deck.Cards,
            deck.DailyNewCardLimit,
            newReviewedToday,
            now);

        return Ok(queue.Select(CardsController.ToDto).ToList());
    }

    [HttpPost]
    [ProducesResponseType(typeof(ReviewResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> SubmitReview([FromBody] SubmitReviewRequest request, CancellationToken ct)
    {
        if (!Enum.IsDefined(typeof(ReviewRating), request.Rating))
        {
            return Problem(
                title: "INVALID_RATING",
                detail: "Rating phải nằm trong khoảng 1 (Again) đến 4 (Easy).",
                statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = User.GetUserId();
        var card = await _dbContext.Cards
            .FirstOrDefaultAsync(c => c.Id == request.CardId && c.Deck != null && c.Deck.UserId == userId, ct);

        if (card is null)
        {
            return NotFound();
        }

        var now = _clock.UtcNow;
        var reviewLog = _sm2Scheduler.ApplyReview(card, request.Rating, now, userId);

        _dbContext.ReviewLogs.Add(reviewLog);
        await _dbContext.SaveChangesAsync(ct);

        return Ok(new ReviewResultDto(
            CardId: card.Id,
            Rating: request.Rating,
            RepetitionCount: card.RepetitionCount,
            IntervalDays: card.IntervalDays,
            EaseFactor: card.EaseFactor,
            NextReviewAt: card.NextReviewAt!.Value));
    }

    [HttpGet("stats")]
    [ProducesResponseType(typeof(StatsOverviewDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStats([FromQuery] int days = 7, CancellationToken ct = default)
    {
        days = Math.Clamp(days, 1, 90);
        var userId = User.GetUserId();
        var now = _clock.UtcNow;

        var logs = await _dbContext.ReviewLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId)
            .ToListAsync(ct);

        var summary = _reviewQueueService.CalculateStats(logs, now);
        var daily = _reviewQueueService.BuildDailyActivity(logs, days, now);

        return Ok(new StatsOverviewDto(summary, daily));
    }
}
