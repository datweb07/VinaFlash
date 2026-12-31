using VinaFlash.Application.Notifications;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>
/// Dịch vụ Feed do hệ thống tự đăng theo kiến trúc Fan-out on Read + Keyset Cursor Pagination.
/// </summary>
public sealed class FeedService : IFeedService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IAgeGuard _ageGuard;
    private readonly UserRestrictionService _restrictions;

    private readonly INotificationService _notifications;

    public FeedService(AppDbContext db, IDateTimeProvider clock,
        IAgeGuard ageGuard,
        INotificationService notifications,
        UserRestrictionService restrictions)
    {
        _restrictions = restrictions;
        _notifications = notifications;
        _db = db;
        _clock = clock;
        _ageGuard = ageGuard;
    }

    public async Task<FeedPageDto> GetFeedAsync(
        Guid currentUserId,
        string? cursor = null,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        int safePageSize = Math.Clamp(pageSize, 1, 50);

        // 1. Tập bạn bè, người bị chặn và người đang theo dõi (Fan-out on Read)
        var friendships = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) &&
                        (f.Status == FriendshipStatus.Accepted || f.Status == FriendshipStatus.Blocked))
            .ToListAsync(ct);

        var friendSet = new HashSet<Guid>();
        var blockedSet = new HashSet<Guid>();
        foreach (var f in friendships)
        {
            var otherId = f.GetOtherUserId(currentUserId);
            if (f.Status == FriendshipStatus.Blocked) blockedSet.Add(otherId);
            else if (f.Status == FriendshipStatus.Accepted) friendSet.Add(otherId);
        }

        var followingIds = await _db.Follows
            .AsNoTracking()
            .Where(f => f.FollowerId == currentUserId)
            .Select(f => f.FolloweeId)
            .ToListAsync(ct);

        var candidateActors = new HashSet<Guid> { currentUserId };
        foreach (var id in friendSet) candidateActors.Add(id);
        foreach (var id in followingIds) candidateActors.Add(id);
        candidateActors.ExceptWith(blockedSet);
        var restrictedActors = await _ageGuard.RestrictedUserIds()
            .Where(id => candidateActors.Contains(id))
            .ToListAsync(ct);
        candidateActors.ExceptWith(restrictedActors);

        // 2. Lấy cài đặt quyền riêng tư hiện hành của từng tác giả (có hiệu lực ngay tức thì)
        var customizations = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => candidateActors.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, ct);

        var allowedActorIds = new List<Guid>();
        foreach (var actorId in candidateActors)
        {
            if (actorId == currentUserId)
            {
                allowedActorIds.Add(actorId);
                continue;
            }

            if (!customizations.TryGetValue(actorId, out var cust))
            {
                // Chưa cấu hình -> mặc định Private & ShowActivityOnFeed = false
                continue;
            }

            bool allowed = FeedTemplateAndCursorEngine.CanViewFeedEvent(
                viewerId: currentUserId,
                actorUserId: actorId,
                eventVisibility: cust.Visibility,
                actorAllowsFeed: cust.ShowActivityOnFeed,
                isFriend: friendSet.Contains(actorId),
                isBlockedEitherWay: blockedSet.Contains(actorId));

            if (allowed)
            {
                allowedActorIds.Add(actorId);
            }
        }

        if (allowedActorIds.Count == 0)
        {
            return new FeedPageDto(Array.Empty<FeedItemDto>(), null, false);
        }

        // 3. Truy vấn ActivityEvents theo con trỏ keyset (CreatedAtUtc DESC, Id DESC)
        bool hasCursor = FeedTemplateAndCursorEngine.TryDecodeCursor(cursor, out var cursorTimeUtc, out var cursorEventId);

        IQueryable<ActivityEvent> query = _db.ActivityEvents
            .AsNoTracking()
            .Where(e => allowedActorIds.Contains(e.UserId));

        if (hasCursor)
        {
            query = query.Where(e => e.CreatedAt <= cursorTimeUtc);
        }

        int fetchBuffer = safePageSize * 3 + 10;
        var rawEvents = await query
            .OrderByDescending(e => e.CreatedAt)
            .ThenByDescending(e => e.Id)
            .Take(fetchBuffer)
            .ToListAsync(ct);

        if (hasCursor)
        {
            rawEvents = rawEvents
                .Where(e => e.CreatedAt < cursorTimeUtc ||
                            (e.CreatedAt == cursorTimeUtc && e.Id.CompareTo(cursorEventId) < 0))
                .ToList();
        }

        if (rawEvents.Count == 0)
        {
            return new FeedPageDto(Array.Empty<FeedItemDto>(), null, false);
        }

        // 4. Gộp sự kiện trùng liên tiếp cùng loại trong cửa sổ 6 giờ
        var candidates = rawEvents
            .Select(e => new FeedTemplateAndCursorEngine.RawFeedCandidate(
                e.Id, e.UserId, e.EventType, e.PayloadJson, e.CreatedAt))
            .ToList();

        var folded = FeedTemplateAndCursorEngine.FoldConsecutiveEvents(candidates);

        bool hasMore = folded.Count > safePageSize || rawEvents.Count == fetchBuffer;
        var pageFolded = folded.Take(safePageSize).ToList();

        // Con trỏ cho trang tiếp theo lấy theo sự kiện cuối cùng thực sự nằm trong trang (sau khi gộp)
        string? nextCursor = null;
        if (hasMore && pageFolded.Count > 0)
        {
            int consumedRawCount = pageFolded.Sum(f => f.AggregatedCount);
            var lastConsumed = rawEvents[Math.Min(consumedRawCount - 1, rawEvents.Count - 1)];
            nextCursor = FeedTemplateAndCursorEngine.EncodeCursor(lastConsumed.CreatedAt, lastConsumed.Id);
        }

        // 5. Bulk load thông tin người dùng, Avatar và cảm xúc (0 N+1)
        var pageActorIds = pageFolded.Select(f => f.Primary.ActorUserId).Distinct().ToList();
        var pageEventIds = pageFolded.Select(f => f.Primary.EventId).ToList();

        var displayNames = await _db.Users
            .AsNoTracking()
            .Where(u => pageActorIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => pageActorIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        var reactions = await _db.ActivityReactions
            .AsNoTracking()
            .Where(r => pageEventIds.Contains(r.ActivityEventId))
            .ToListAsync(ct);

        var reactionsByEvent = reactions
            .GroupBy(r => r.ActivityEventId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var items = pageFolded.Select(f =>
        {
            var ev = f.Primary;
            customizations.TryGetValue(ev.ActorUserId, out var cust);
            avatars.TryGetValue(ev.ActorUserId, out var av);

            string username = cust?.Username ?? $"learner_{ev.ActorUserId.ToString("N")[..8]}";
            string displayName = displayNames.GetValueOrDefault(ev.ActorUserId, username);
            var (headline, detail) = FeedTemplateAndCursorEngine.RenderMessage(
                displayName, ev.EventType, ev.PayloadJson, f.AggregatedCount, f.OtherActors);

            reactionsByEvent.TryGetValue(ev.EventId, out var evReactions);
            evReactions ??= new List<ActivityReaction>();

            var breakdown = evReactions
                .GroupBy(r => r.Reaction)
                .Select(g => new FeedReactionSummaryDto(g.Key, g.Count()))
                .OrderByDescending(x => x.Count)
                .ToList();

            ReactionType? myReaction = evReactions
                .FirstOrDefault(r => r.UserId == currentUserId)?.Reaction;

            return new FeedItemDto(
                EventId: ev.EventId,
                ActorUserId: ev.ActorUserId,
                ActorDisplayName: displayName,
                ActorUsername: username,
                ActorAvatar: av is not null ? ToConfigDto(av) : AvatarDefaults.For(ev.ActorUserId),
                EventType: ev.EventType,
                HeadlineText: headline,
                DetailText: detail,
                CreatedAtUtc: ev.CreatedAtUtc,
                TotalReactions: evReactions.Count,
                MyReaction: myReaction,
                ReactionBreakdown: breakdown,
                CanSendGift: ev.ActorUserId != currentUserId && friendSet.Contains(ev.ActorUserId),
                AggregatedCount: f.AggregatedCount);
        }).ToList();

        return new FeedPageDto(items, nextCursor, hasMore);
    }

    public async Task<Result<ToggleReactionResponse>> ToggleReactionAsync(
        Guid currentUserId,
        Guid eventId,
        ReactionType reaction,
        CancellationToken ct = default)
    {
        var ev = await _db.ActivityEvents.AsNoTracking().FirstOrDefaultAsync(e => e.Id == eventId, ct);
        if (ev is null)
        {
            return Result<ToggleReactionResponse>.Failure("EVENT_NOT_FOUND", "Không tìm thấy hoạt động.");
        }

        // Chống IDOR: kiểm tra người dùng có quyền xem sự kiện này không trước khi cho thả cảm xúc
        if (ev.UserId != currentUserId)
        {
            var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, ev.UserId);
            var friendship = await _db.Friendships
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

            bool isBlocked = friendship?.Status == FriendshipStatus.Blocked;
            bool isFriend = friendship?.Status == FriendshipStatus.Accepted;

            var cust = await _db.UserProfileCustomizations
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.UserId == ev.UserId, ct);

            bool canView = cust is not null && FeedTemplateAndCursorEngine.CanViewFeedEvent(
                viewerId: currentUserId,
                actorUserId: ev.UserId,
                eventVisibility: cust.Visibility,
                actorAllowsFeed: cust.ShowActivityOnFeed,
                isFriend: isFriend,
                isBlockedEitherWay: isBlocked);

            if (!canView || await _ageGuard.IsRestrictedAsync(ev.UserId, ct))
            {
                return Result<ToggleReactionResponse>.Failure("EVENT_NOT_FOUND", "Không tìm thấy hoạt động.");
            }
        }

        var now = _clock.UtcNow;
        var existing = await _db.ActivityReactions
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(r => r.ActivityEventId == eventId && r.UserId == currentUserId, ct);

        if ((existing is null || existing.IsDeleted || existing.Reaction != reaction)
            && await _restrictions.IsRestrictedAsync(currentUserId, RestrictedBehavior.Reactions, ct))
            return Result<ToggleReactionResponse>.Failure(UserRestrictionService.ErrorCode, UserRestrictionService.Message);

        ReactionType? myReaction;
        if (existing is not null && !existing.IsDeleted)
        {
            if (existing.Reaction == reaction)
            {
                // Bấm lại đúng cảm xúc hiện tại -> gỡ bỏ (toggle off)
                existing.SoftDelete(now);
                myReaction = null;
            }
            else
            {
                // Đổi sang biểu tượng khác
                existing.Reaction = reaction;
                existing.MarkUpdated(now);
                myReaction = reaction;
            }
        }
        else if (existing is not null && existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.Reaction = reaction;
            existing.MarkUpdated(now);
            myReaction = reaction;
        }
        else
        {
            _db.ActivityReactions.Add(new ActivityReaction
            {
                ActivityEventId = eventId,
                UserId = currentUserId,
                Reaction = reaction,
                CreatedAt = now,
                UpdatedAt = now
            });
            myReaction = reaction;
        }

        await _db.SaveChangesAsync(ct);

        if (myReaction is not null && ev.UserId != currentUserId)
        {
            var myName = await _db.Users.AsNoTracking().Where(u => u.Id == currentUserId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct);
            await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
                ev.UserId, NotificationCategory.FeedReaction, myName,
                DedupeKey: $"react:{eventId:N}:{currentUserId:N}"), ct);
        }

        var allReactions = await _db.ActivityReactions
            .AsNoTracking()
            .Where(r => r.ActivityEventId == eventId)
            .ToListAsync(ct);

        var breakdown = allReactions
            .GroupBy(r => r.Reaction)
            .Select(g => new FeedReactionSummaryDto(g.Key, g.Count()))
            .OrderByDescending(x => x.Count)
            .ToList();

        return Result<ToggleReactionResponse>.Success(new ToggleReactionResponse(
            EventId: eventId,
            MyReaction: myReaction,
            TotalReactions: allReactions.Count,
            ReactionBreakdown: breakdown));
    }

    private static AvatarConfigDto ToConfigDto(UserAvatar a) => new(
        a.BackgroundCode,
        a.BodyCode,
        a.FaceCode,
        a.HairCode,
        a.HatCode,
        a.AccessoryCode,
        a.FrameCode);
}
