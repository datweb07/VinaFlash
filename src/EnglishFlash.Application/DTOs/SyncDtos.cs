using EnglishFlash.Domain.Enums;

namespace EnglishFlash.Application.DTOs;

public record SyncDeckDto(
    Guid Id,
    string Name,
    string? Description,
    int DailyNewCardLimit,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncCardDto(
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
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncReviewLogDto(
    Guid Id,
    Guid CardId,
    ReviewRating Rating,
    int PreviousIntervalDays,
    int NewIntervalDays,
    double NewEaseFactor,
    DateTime ReviewedAt,
    DateTime CreatedAt,
    DateTime UpdatedAt,
    bool IsDeleted);

public record SyncPullResponse(
    DateTime ServerTimestampUtc,
    IReadOnlyList<SyncDeckDto> Decks,
    IReadOnlyList<SyncCardDto> Cards,
    IReadOnlyList<SyncReviewLogDto> ReviewLogs);

public record SyncPushRequest(
    IReadOnlyList<SyncDeckDto> Decks,
    IReadOnlyList<SyncCardDto> Cards,
    IReadOnlyList<SyncReviewLogDto> ReviewLogs);

public record SyncPushResponse(
    DateTime ServerTimestampUtc,
    int DecksUpserted,
    int CardsUpserted,
    int ReviewLogsInserted,
    int ConflictsResolvedByServer);

public record SyncSummaryDto(
    bool IsSuccess,
    string Message,
    DateTime? SyncedAtUtc,
    int PushedDecks = 0,
    int PushedCards = 0,
    int PushedLogs = 0,
    int PulledDecks = 0,
    int PulledCards = 0,
    int PulledLogs = 0,
    int ConflictsResolved = 0);
