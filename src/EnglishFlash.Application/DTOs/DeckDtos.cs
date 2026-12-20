namespace EnglishFlash.Application.DTOs;

public record DeckDto(
    Guid Id,
    string Name,
    string? Description,
    int DailyNewCardLimit,
    int TotalCards,
    int DueCards,
    int NewCards,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record CreateDeckRequest(
    string Name,
    string? Description,
    int DailyNewCardLimit = 20);

public record UpdateDeckRequest(
    string Name,
    string? Description,
    int DailyNewCardLimit);
