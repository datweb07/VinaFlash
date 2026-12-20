using System.Text;
using EnglishFlash.Api.Extensions;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Application.Services;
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
public sealed class DecksController : ControllerBase
{
    private const long MaxCsvBytes = 2 * 1024 * 1024; // 2 MB

    private readonly AppDbContext _dbContext;
    private readonly IDateTimeProvider _clock;
    private readonly IValidator<CreateDeckRequest> _createValidator;
    private readonly IValidator<UpdateDeckRequest> _updateValidator;

    public DecksController(
        AppDbContext dbContext,
        IDateTimeProvider clock,
        IValidator<CreateDeckRequest> createValidator,
        IValidator<UpdateDeckRequest> updateValidator)
    {
        _dbContext = dbContext;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    [HttpGet]
    [ProducesResponseType(typeof(PagedResult<DeckDto>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetAll(
        [FromQuery] string? search,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _dbContext.Decks
            .AsNoTracking()
            .Where(d => d.UserId == userId);

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLower();
            query = query.Where(d =>
                d.Name.ToLower().Contains(keyword) ||
                (d.Description != null && d.Description.ToLower().Contains(keyword)));
        }

        int totalCount = await query.CountAsync(ct);
        var now = _clock.UtcNow;

        var items = await query
            .OrderByDescending(d => d.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(d => new DeckDto(
                d.Id,
                d.Name,
                d.Description,
                d.DailyNewCardLimit,
                d.Cards.Count,
                d.Cards.Count(c => !(c.RepetitionCount == 0 && c.LastReviewedAt == null) && c.NextReviewAt != null && c.NextReviewAt <= now),
                d.Cards.Count(c => c.RepetitionCount == 0 && c.LastReviewedAt == null),
                d.CreatedAt,
                d.UpdatedAt))
            .ToListAsync(ct);

        int totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        return Ok(new PagedResult<DeckDto>(items, page, pageSize, totalCount, totalPages));
    }

    [HttpGet("{id:guid}")]
    [ProducesResponseType(typeof(DeckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var now = _clock.UtcNow;

        var deck = await _dbContext.Decks
            .AsNoTracking()
            .Where(d => d.Id == id && d.UserId == userId)
            .Select(d => new DeckDto(
                d.Id,
                d.Name,
                d.Description,
                d.DailyNewCardLimit,
                d.Cards.Count,
                d.Cards.Count(c => !(c.RepetitionCount == 0 && c.LastReviewedAt == null) && c.NextReviewAt != null && c.NextReviewAt <= now),
                d.Cards.Count(c => c.RepetitionCount == 0 && c.LastReviewedAt == null),
                d.CreatedAt,
                d.UpdatedAt))
            .FirstOrDefaultAsync(ct);

        return deck is null ? NotFound() : Ok(deck);
    }

    [HttpPost]
    [ProducesResponseType(typeof(DeckDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create([FromBody] CreateDeckRequest request, CancellationToken ct)
    {
        var validation = await _createValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        var now = _clock.UtcNow;

        var deck = new Deck
        {
            UserId = userId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            DailyNewCardLimit = request.DailyNewCardLimit,
            CreatedAt = now,
            UpdatedAt = now
        };

        _dbContext.Decks.Add(deck);
        await _dbContext.SaveChangesAsync(ct);

        var dto = new DeckDto(deck.Id, deck.Name, deck.Description, deck.DailyNewCardLimit, 0, 0, 0, deck.CreatedAt, deck.UpdatedAt);
        return CreatedAtAction(nameof(GetById), new { id = deck.Id }, dto);
    }

    [HttpPut("{id:guid}")]
    [ProducesResponseType(typeof(DeckDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Update(Guid id, [FromBody] UpdateDeckRequest request, CancellationToken ct)
    {
        var validation = await _updateValidator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ValidationProblem(new ValidationProblemDetails(validation.ToDictionary()));
        }

        var userId = User.GetUserId();
        var deck = await _dbContext.Decks
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct);

        if (deck is null)
        {
            return NotFound();
        }

        var now = _clock.UtcNow;
        deck.Name = request.Name.Trim();
        deck.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        deck.DailyNewCardLimit = request.DailyNewCardLimit;
        deck.MarkUpdated(now);

        await _dbContext.SaveChangesAsync(ct);

        var dto = new DeckDto(
            deck.Id,
            deck.Name,
            deck.Description,
            deck.DailyNewCardLimit,
            deck.Cards.Count,
            deck.Cards.Count(c => c.IsDue(now)),
            deck.Cards.Count(c => c.IsNew),
            deck.CreatedAt,
            deck.UpdatedAt);

        return Ok(dto);
    }

    [HttpDelete("{id:guid}")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var deck = await _dbContext.Decks
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct);

        if (deck is null)
        {
            return NotFound();
        }

        var now = _clock.UtcNow;
        deck.SoftDelete(now);
        foreach (var card in deck.Cards)
        {
            card.SoftDelete(now);
        }

        await _dbContext.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("{id:guid}/export-csv")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ExportCsv(Guid id, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var deck = await _dbContext.Decks
            .AsNoTracking()
            .Include(d => d.Cards)
            .FirstOrDefaultAsync(d => d.Id == id && d.UserId == userId, ct);

        if (deck is null)
        {
            return NotFound();
        }

        var csv = CsvCardHelper.ExportToCsv(deck.Cards.OrderBy(c => c.CreatedAt));
        // Thêm UTF-8 BOM để Microsoft Excel hiển thị đúng dấu tiếng Việt
        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(csv)).ToArray();
        var safeFileName = $"{deck.Name.Trim().Replace(' ', '_')}.csv";

        return File(bytes, "text/csv; charset=utf-8", safeFileName);
    }

    [HttpPost("{id:guid}/import-csv")]
    [ProducesResponseType(typeof(CsvImportResultDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ImportCsv(Guid id, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0)
        {
            return Problem(title: "EMPTY_FILE", detail: "Vui lòng chọn file CSV không rỗng.", statusCode: StatusCodes.Status400BadRequest);
        }

        if (file.Length > MaxCsvBytes)
        {
            return Problem(title: "FILE_TOO_LARGE", detail: "Kích thước file CSV tối đa 2 MB.", statusCode: StatusCodes.Status400BadRequest);
        }

        var userId = User.GetUserId();
        bool ownsDeck = await _dbContext.Decks.AnyAsync(d => d.Id == id && d.UserId == userId, ct);
        if (!ownsDeck)
        {
            return NotFound();
        }

        using var reader = new StreamReader(file.OpenReadStream(), Encoding.UTF8);
        var content = await reader.ReadToEndAsync(ct);

        var (cards, errors) = CsvCardHelper.ParseFromCsv(content, id, _clock.UtcNow);
        if (cards.Count > 0)
        {
            _dbContext.Cards.AddRange(cards);
            await _dbContext.SaveChangesAsync(ct);
        }

        return Ok(new CsvImportResultDto(
            ImportedCount: cards.Count,
            SkippedCount: errors.Count,
            Errors: errors));
    }
}
