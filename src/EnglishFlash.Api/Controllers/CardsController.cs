using EnglishFlash.Api.Extensions;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Server.Persistence;
using FluentValidation;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EnglishFlash.Api.Controllers;

[ApiController]
[Authorize]
[Route("api/[controller]")]
public sealed class CardsController : ControllerBase
{
    private readonly AppDbContext _dbContext;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateCardRequest> _createValidator;
    private readonly IValidator<UpdateCardRequest> _updateValidator;

    public CardsController(
        AppDbContext dbContext,
        IDateTimeProvider clock,
        IValidator<CreateCardRequest> createValidator,
        IValidator<UpdateCardRequest> updateValidator)
    {
        _dbContext = dbContext;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<CardDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] Guid? deckId,
        [FromQuery] string? search,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var now = _clock.UtcNow;

        // Chống IDOR: luôn kiểm tra Deck.UserId == userId
        var query = _dbContext.Cards
            .AsNoTracking()
            .Where(c => c.Deck != null && c.Deck.UserId == userId);

        if (deckId.HasValue)
        {
            query = query.Where(c => c.DeckId == deckId.Value);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLower();
            query = query.Where(c =>
                c.FrontText.ToLower().Contains(keyword) ||
                c.BackText.ToLower().Contains(keyword));
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = status.Trim().ToLowerInvariant() switch
            {
                "new" => query.Where(c => c.RepetitionCount == 0 && c.LastReviewedAt == null),
                "due" => query.Where(c => !(c.RepetitionCount == 0 && c.LastReviewedAt == null) && c.NextReviewAt != null && c.NextReviewAt <= now),
                "mastered" => query.Where(c => c.IntervalDays >= 7),
                _ => query
            };
        }

        int totalCount = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(c => c.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(c => ToDto(c))
            .ToListAsync(ct);

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResult<CardDto>(items, page, pageSize, totalCount, totalPages));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(CardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var card = await _dbContext.Cards
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Id == id && c.Deck != null && c.Deck.UserId == userId, ct);

        return card is null ? NotFound() : Ok(ToDto(card));
    }

    [HttpPost]
    [ProducesResponseType(typeof(CardDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Create([FromBody] CreateCardRequest request, CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        bool ownsDeck = await _dbContext.Decks.AnyAsync(d => d.Id == request.DeckId && d.UserId == userId, ct);
        if (!ownsDeck)
        {
            return NotFound();
        }

        var now = _clock.UtcNow;
        var card = new Card
        {
            DeckId = request.DeckId,
            FrontText = request.FrontText.Trim(),
            BackText = request.BackText.Trim(),
            Phonetic = Normalize(request.Phonetic),
            ExampleSentence = Normalize(request.ExampleSentence),
            Notes = Normalize(request.Notes),
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.Cards.Add(card);
        await _dbContext.SaveChangesAsync(ct);

        return CreatedAtAction(nameof(GetById), new { id = card.Id }, ToDto(card));
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(CardDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateCardRequest request, CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        var card = await _dbContext.Cards
            .FirstOrDefaultAsync(c => c.Id == id && c.Deck != null && c.Deck.UserId == userId, ct);

        if (card is null)
        {
            return NotFound();
        }

        card.FrontText = request.FrontText.Trim();
        card.BackText = request.BackText.Trim();
        card.Phonetic = Normalize(request.Phonetic);
        card.ExampleSentence = Normalize(request.ExampleSentence);
        card.Notes = Normalize(request.Notes);
        card.MarkUpdated(_clock.UtcNow);

        await _dbContext.SaveChangesAsync(ct);
        return Ok(ToDto(card));
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var card = await _dbContext.Cards
            .FirstOrDefaultAsync(c => c.Id == id && c.Deck != null && c.Deck.UserId == userId, ct);

        if (card is null)
        {
            return NotFound();
        }

        card.SoftDelete(_clock.UtcNow);
        await _dbContext.SaveChangesAsync(ct);
        return NoContent();
    }

    private static string? Normalize(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static CardDto ToDto(Card c) => new(
        c.Id,
        c.DeckId,
        c.FrontText,
        c.BackText,
        c.Phonetic,
        c.ExampleSentence,
        c.Notes,
        c.RepetitionCount,
        c.IntervalDays,
        c.EaseFactor,
        c.NextReviewAt,
        c.LastReviewedAt,
        c.CreatedAt,
        c.UpdatedAt);
}
