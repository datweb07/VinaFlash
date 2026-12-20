namespace EnglishFlash.Application.DTOs;

public record CardDto(
    Guid Id,
    Guid DeckId,
    string FrontText,
    string BackText,
    string? Phonetic,
    string? ExampleSentence,
    string? Notes,
    int RepetitionCount,
    int IntervalDays,
    double EaseFactor,
    DateTime? NextReviewAt,
    DateTime? LastReviewedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt);

public record CreateCardRequest(
    Guid DeckId,
    string FrontText,
    string BackText,
    string? Phonetic,
    string? ExampleSentence,
    string? Notes);

public record UpdateCardRequest(
    string FrontText,
    string BackText,
    string? Phonetic,
    string? ExampleSentence,
    string? Notes);
