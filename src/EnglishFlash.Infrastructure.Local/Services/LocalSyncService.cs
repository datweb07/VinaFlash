using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Domain.Entities;
using EnglishFlash.Infrastructure.Local.Persistence;
using EnglishFlash.Infrastructure.Local.Persistence.Models;

namespace EnglishFlash.Infrastructure.Local.Services;

/// <summary>
/// Đồng bộ hai chiều Offline-First giữa SQLite local và EnglishFlash.Api:
/// 1. Push thay đổi local kể từ lần sync cuối lên Server
/// 2. Pull thay đổi từ Server về và gộp bằng Last-Write-Wins (UpdatedAt UTC)
/// </summary>
public sealed class LocalSyncService : ISyncService
{
    private readonly LocalDbContext _dbContext;
    private readonly IDeckRepository _deckRepository;
    private readonly ICardRepository _cardRepository;
    private readonly IReviewLogRepository _reviewLogRepository;
    private readonly IApiClient _apiClient;
    private readonly ITokenStorageService _tokenStorage;

    public DateTime? LastSyncedAtUtc => _tokenStorage.GetLastSyncedAtUtc();

    public LocalSyncService(
        LocalDbContext dbContext,
        IDeckRepository deckRepository,
        ICardRepository cardRepository,
        IReviewLogRepository reviewLogRepository,
        IApiClient apiClient,
        ITokenStorageService tokenStorage)
    {
        _dbContext = dbContext;
        _deckRepository = deckRepository;
        _cardRepository = cardRepository;
        _reviewLogRepository = reviewLogRepository;
        _apiClient = apiClient;
        _tokenStorage = tokenStorage;
    }

    public async Task<SyncSummaryDto> SyncNowAsync(CancellationToken ct = default)
    {
        var token = await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            return new SyncSummaryDto(false, "Vui lòng đăng nhập để đồng bộ dữ liệu.", LastSyncedAtUtc);
        }

        var sinceUtc = _tokenStorage.GetLastSyncedAtUtc();

        // 1. Lấy delta local kể từ lần đồng bộ trước
        var localDecks = await _deckRepository.GetUpdatedSinceAsync(sinceUtc, ct).ConfigureAwait(false);
        var localCards = await _cardRepository.GetUpdatedSinceAsync(sinceUtc, ct).ConfigureAwait(false);
        var localLogs = await _reviewLogRepository.GetUpdatedSinceAsync(sinceUtc, ct).ConfigureAwait(false);

        int pushedDecks = 0, pushedCards = 0, pushedLogs = 0, conflicts = 0;

        if (localDecks.Count > 0 || localCards.Count > 0 || localLogs.Count > 0)
        {
            var pushRequest = new SyncPushRequest(
                Decks: localDecks.Select(d => new SyncDeckDto(
                    d.Id, d.Name, d.Description, d.DailyNewCardLimit, d.CreatedAt, d.UpdatedAt, d.IsDeleted)).ToList(),
                Cards: localCards.Select(c => new SyncCardDto(
                    c.Id, c.DeckId, c.FrontText, c.BackText, c.Phonetic, c.ExampleSentence, c.Notes,
                    c.RepetitionCount, c.IntervalDays, c.EaseFactor, c.NextReviewAt, c.LastReviewedAt,
                    c.CreatedAt, c.UpdatedAt, c.IsDeleted)).ToList(),
                ReviewLogs: localLogs.Select(l => new SyncReviewLogDto(
                    l.Id, l.CardId, l.Rating, l.PreviousIntervalDays, l.NewIntervalDays,
                    l.NewEaseFactor, l.ReviewedAt, l.CreatedAt, l.UpdatedAt, l.IsDeleted)).ToList());

            var pushResult = await _apiClient.PushAsync(pushRequest, ct).ConfigureAwait(false);
            if (!pushResult.IsSuccess || pushResult.Value is null)
            {
                return new SyncSummaryDto(false, pushResult.ErrorMessage ?? "Đẩy dữ liệu lên máy chủ thất bại.", sinceUtc);
            }

            pushedDecks = pushResult.Value.DecksUpserted;
            pushedCards = pushResult.Value.CardsUpserted;
            pushedLogs = pushResult.Value.ReviewLogsInserted;
            conflicts = pushResult.Value.ConflictsResolvedByServer;
        }

        // 2. Kéo delta từ Server về
        var pullResult = await _apiClient.PullAsync(sinceUtc, ct).ConfigureAwait(false);
        if (!pullResult.IsSuccess || pullResult.Value is null)
        {
            return new SyncSummaryDto(false, pullResult.ErrorMessage ?? "Kéo dữ liệu từ máy chủ thất bại.", sinceUtc);
        }

        var pulled = pullResult.Value;
        var user = await _tokenStorage.GetCachedUserAsync().ConfigureAwait(false);
        var conn = await _dbContext.GetConnectionAsync(ct).ConfigureAwait(false);

        int appliedDecks = 0, appliedCards = 0, appliedLogs = 0;

        // 3. Gộp vào SQLite local theo chiến lược Last-Write-Wins (UpdatedAt UTC)
        foreach (var remoteDeck in pulled.Decks)
        {
            var existing = await conn.FindAsync<DeckRecord>(remoteDeck.Id).ConfigureAwait(false);
            var remoteUpdated = remoteDeck.UpdatedAt.ToUniversalTime();

            if (existing is null || remoteUpdated >= DateTime.SpecifyKind(existing.UpdatedAt, DateTimeKind.Utc))
            {
                await conn.InsertOrReplaceAsync(DeckRecord.FromDomain(new Deck
                {
                    Id = remoteDeck.Id,
                    UserId = user?.Id,
                    Name = remoteDeck.Name,
                    Description = remoteDeck.Description,
                    DailyNewCardLimit = remoteDeck.DailyNewCardLimit,
                    CreatedAt = remoteDeck.CreatedAt.ToUniversalTime(),
                    UpdatedAt = remoteUpdated,
                    IsDeleted = remoteDeck.IsDeleted
                })).ConfigureAwait(false);
                appliedDecks++;
            }
        }

        foreach (var remoteCard in pulled.Cards)
        {
            var existing = await conn.FindAsync<CardRecord>(remoteCard.Id).ConfigureAwait(false);
            var remoteUpdated = remoteCard.UpdatedAt.ToUniversalTime();

            if (existing is null || remoteUpdated >= DateTime.SpecifyKind(existing.UpdatedAt, DateTimeKind.Utc))
            {
                await conn.InsertOrReplaceAsync(CardRecord.FromDomain(new Card
                {
                    Id = remoteCard.Id,
                    DeckId = remoteCard.DeckId,
                    FrontText = remoteCard.FrontText,
                    BackText = remoteCard.BackText,
                    Phonetic = remoteCard.Phonetic,
                    ExampleSentence = remoteCard.ExampleSentence,
                    Notes = remoteCard.Notes,
                    RepetitionCount = remoteCard.RepetitionCount,
                    IntervalDays = remoteCard.IntervalDays,
                    EaseFactor = remoteCard.EaseFactor,
                    NextReviewAt = remoteCard.NextReviewAt?.ToUniversalTime(),
                    LastReviewedAt = remoteCard.LastReviewedAt?.ToUniversalTime(),
                    CreatedAt = remoteCard.CreatedAt.ToUniversalTime(),
                    UpdatedAt = remoteUpdated,
                    IsDeleted = remoteCard.IsDeleted
                })).ConfigureAwait(false);
                appliedCards++;
            }
        }

        foreach (var remoteLog in pulled.ReviewLogs)
        {
            var existing = await conn.FindAsync<ReviewLogRecord>(remoteLog.Id).ConfigureAwait(false);
            if (existing is null)
            {
                await conn.InsertOrReplaceAsync(ReviewLogRecord.FromDomain(new ReviewLog
                {
                    Id = remoteLog.Id,
                    CardId = remoteLog.CardId,
                    UserId = user?.Id,
                    Rating = remoteLog.Rating,
                    PreviousIntervalDays = remoteLog.PreviousIntervalDays,
                    NewIntervalDays = remoteLog.NewIntervalDays,
                    NewEaseFactor = remoteLog.NewEaseFactor,
                    ReviewedAt = remoteLog.ReviewedAt.ToUniversalTime(),
                    CreatedAt = remoteLog.CreatedAt.ToUniversalTime(),
                    UpdatedAt = remoteLog.UpdatedAt.ToUniversalTime(),
                    IsDeleted = remoteLog.IsDeleted
                })).ConfigureAwait(false);
                appliedLogs++;
            }
        }

        // 4. Lưu mốc đồng bộ mới do Server cấp (tránh lệch đồng hồ thiết bị)
        _tokenStorage.SetLastSyncedAtUtc(pulled.ServerTimestampUtc);

        var summaryMessage =
            $"Đồng bộ thành công! Đẩy lên: {pushedDecks} bộ thẻ, {pushedCards} thẻ, {pushedLogs} log • Kéo về: {appliedDecks} bộ thẻ, {appliedCards} thẻ, {appliedLogs} log.";

        return new SyncSummaryDto(
            IsSuccess: true,
            Message: summaryMessage,
            SyncedAtUtc: pulled.ServerTimestampUtc,
            PushedDecks: pushedDecks,
            PushedCards: pushedCards,
            PushedLogs: pushedLogs,
            PulledDecks: appliedDecks,
            PulledCards: appliedCards,
            PulledLogs: appliedLogs,
            ConflictsResolved: conflicts);
    }
}
