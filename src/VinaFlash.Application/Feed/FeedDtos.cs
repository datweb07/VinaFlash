using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Feed;

public sealed record FeedReactionSummaryDto(
    ReactionType Type,
    int Count);

public sealed record FeedItemDto(
    Guid EventId,
    Guid ActorUserId,
    string ActorDisplayName,
    string ActorUsername,
    AvatarConfigDto ActorAvatar,
    ActivityEventType EventType,
    string HeadlineText,
    string? DetailText,
    DateTime CreatedAtUtc,
    int TotalReactions,
    ReactionType? MyReaction,
    IReadOnlyList<FeedReactionSummaryDto> ReactionBreakdown,
    bool CanSendGift,
    int AggregatedCount = 1);

public sealed record FeedPageDto(
    IReadOnlyList<FeedItemDto> Items,
    string? NextCursor,
    bool HasMore);

public sealed record ToggleReactionRequest(ReactionType Reaction);

public sealed record ToggleReactionResponse(
    Guid EventId,
    ReactionType? MyReaction,
    int TotalReactions,
    IReadOnlyList<FeedReactionSummaryDto> ReactionBreakdown);

public interface IFeedService
{
    Task<FeedPageDto> GetFeedAsync(
        Guid currentUserId,
        string? cursor = null,
        int pageSize = 20,
        CancellationToken ct = default);

    Task<Result<ToggleReactionResponse>> ToggleReactionAsync(
        Guid currentUserId,
        Guid eventId,
        ReactionType reaction,
        CancellationToken ct = default);
}
