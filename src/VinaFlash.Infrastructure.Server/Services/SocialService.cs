using VinaFlash.Application.Notifications;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.Social;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;
using VinaFlash.Infrastructure.Server.Persistence;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class SocialService : ISocialService
{
    private readonly AppDbContext _db;
    private readonly IDateTimeProvider _clock;
    private readonly IStreakService _streakService;
    private readonly IAgeGuard _ageGuard;
    private readonly UserRestrictionService _restrictions;

    private readonly INotificationService _notifications;

    public SocialService(AppDbContext db, IDateTimeProvider clock,
        IStreakService streakService,
        IAgeGuard ageGuard,
        INotificationService notifications,
        UserRestrictionService restrictions)
    {
        _restrictions = restrictions;
        _notifications = notifications;
        _db = db;
        _clock = clock;
        _streakService = streakService;
        _ageGuard = ageGuard;
    }

    public async Task<PrivacySettingsDto> GetPrivacySettingsAsync(Guid userId, CancellationToken ct = default)
    {
        var customization = await GetOrCreateCustomizationAsync(userId, ct);
        return new PrivacySettingsDto(
            customization.Visibility,
            customization.ShowStreakOnProfile,
            customization.ShowActivityOnFeed);
    }

    public async Task<PrivacySettingsDto> UpdatePrivacySettingsAsync(
        Guid userId,
        PrivacySettingsDto settings,
        CancellationToken ct = default)
    {
        // Dưới 16 tuổi: hồ sơ luôn Riêng tư, dù app cũ gửi giá trị nào
        bool restricted = await _ageGuard.IsRestrictedAsync(userId, ct);
        var customization = await GetOrCreateCustomizationAsync(userId, ct);
        customization.Visibility = restricted ? ProfileVisibility.Private : settings.Visibility;
        customization.ShowStreakOnProfile = !restricted && settings.ShowStreakOnProfile;
        customization.ShowActivityOnFeed = !restricted && settings.ShowActivityOnFeed;
        customization.MarkUpdated(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);

        return new PrivacySettingsDto(
            customization.Visibility,
            customization.ShowStreakOnProfile,
            customization.ShowActivityOnFeed);
    }

    public async Task<Result<IReadOnlyList<UserSearchResultDto>>> SearchUsersAsync(
        Guid currentUserId,
        string query,
        CancellationToken ct = default)
    {
        if (SocialPrivacyPolicy.IsLikelyEmailQuery(query))
        {
            return Result<IReadOnlyList<UserSearchResultDto>>.Failure(
                "EMAIL_SEARCH_FORBIDDEN",
                "Không hỗ trợ tìm kiếm theo email vì lý do bảo mật. Hãy nhập tên người dùng hoặc mã kết bạn.");
        }

        string trimmed = query?.Trim() ?? string.Empty;
        if (trimmed.Length < 2)
        {
            return Result<IReadOnlyList<UserSearchResultDto>>.Failure(
                "QUERY_TOO_SHORT",
                "Vui lòng nhập ít nhất 2 ký tự (tên người dùng hoặc mã kết bạn).");
        }

        string qLower = trimmed.ToLowerInvariant();
        string qUpper = trimmed.ToUpperInvariant();

        var restrictedIds = _ageGuard.RestrictedUserIds();
        var named = _db.Users.Where(u => !u.IsLocked && (u.DisplayName.Contains(trimmed) || u.DisplayName.ToLower().Contains(qLower))).Select(u => u.Id);
        var matches = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => c.UserId != currentUserId &&
                        !restrictedIds.Contains(c.UserId) &&
                        (c.Username.Contains(qLower) || c.FriendCode == qUpper
                         // Tên hiển thị thường là tên thật: người để Riêng tư không bị tìm ra bằng tên này
                         || (c.Visibility != ProfileVisibility.Private && (named.Contains(c.UserId)))))
            .OrderBy(c => c.Username)
            .Take(25)
            .ToListAsync(ct);

        if (matches.Count == 0)
        {
            return Result<IReadOnlyList<UserSearchResultDto>>.Success(Array.Empty<UserSearchResultDto>());
        }

        var candidateIds = matches.Select(m => m.UserId).ToList();

        var friendships = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == currentUserId && candidateIds.Contains(f.UserBId)) ||
                        (f.UserBId == currentUserId && candidateIds.Contains(f.UserAId)))
            .ToListAsync(ct);

        var friendshipByOther = friendships.ToDictionary(f => f.GetOtherUserId(currentUserId));

        // Ẩn hoàn toàn người đã chặn hoặc đang chặn mình
        var visibleMatches = matches
            .Where(m => !friendshipByOther.TryGetValue(m.UserId, out var rel) || rel.Status != FriendshipStatus.Blocked)
            .Take(20)
            .ToList();

        if (visibleMatches.Count == 0)
        {
            return Result<IReadOnlyList<UserSearchResultDto>>.Success(Array.Empty<UserSearchResultDto>());
        }

        var visibleIds = visibleMatches.Select(m => m.UserId).ToList();

        var displayNames = await _db.Users
            .AsNoTracking()
            .Where(u => visibleIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => visibleIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        var titleCodes = visibleMatches
            .Where(m => !string.IsNullOrWhiteSpace(m.SelectedTitleCode))
            .Select(m => m.SelectedTitleCode!)
            .Distinct()
            .ToList();

        var titleNames = titleCodes.Count == 0
            ? new Dictionary<string, string>()
            : await _db.ProfileTitles
                .AsNoTracking()
                .Where(t => titleCodes.Contains(t.Code))
                .ToDictionaryAsync(t => t.Code, t => t.Name, ct);

        var followingSet = (await _db.Follows
            .AsNoTracking()
            .Where(f => f.FollowerId == currentUserId && visibleIds.Contains(f.FolloweeId))
            .Select(f => f.FolloweeId)
            .ToListAsync(ct)).ToHashSet();

        var results = visibleMatches.Select(m =>
        {
            friendshipByOther.TryGetValue(m.UserId, out var rel);
            string displayName = displayNames.GetValueOrDefault(m.UserId, m.Username);
            string? titleName = m.SelectedTitleCode is not null ? titleNames.GetValueOrDefault(m.SelectedTitleCode) : null;
            var avatarDto = avatars.TryGetValue(m.UserId, out var av) ? ToConfigDto(av) : AvatarDefaults.For(m.UserId);

            return new UserSearchResultDto(
                UserId: m.UserId,
                DisplayName: displayName,
                Username: m.Username,
                TitleName: titleName,
                Avatar: avatarDto,
                RelationshipStatus: rel?.Status,
                IsIncomingRequest: rel is { Status: FriendshipStatus.Pending } && rel.RequesterId != currentUserId,
                IsFollowing: followingSet.Contains(m.UserId));
        }).ToList();

        return Result<IReadOnlyList<UserSearchResultDto>>.Success(results);
    }

    public async Task<IReadOnlyList<FriendSummaryDto>> GetFriendsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var restrictedIds = _ageGuard.RestrictedUserIds();
        var friendships = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) &&
                        !restrictedIds.Contains(f.UserAId == currentUserId ? f.UserBId : f.UserAId) &&
                        f.Status == FriendshipStatus.Accepted)
            .OrderByDescending(f => f.AcceptedAtUtc ?? f.UpdatedAt)
            .ToListAsync(ct);

        if (friendships.Count == 0)
        {
            return Array.Empty<FriendSummaryDto>();
        }

        var friendIds = friendships.Select(f => f.GetOtherUserId(currentUserId)).Distinct().ToList();

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => friendIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var customizations = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => friendIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, ct);

        var stats = await _db.UserProfileStats
            .AsNoTracking()
            .Where(s => friendIds.Contains(s.UserId))
            .ToDictionaryAsync(s => s.UserId, ct);

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => friendIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        var titleCodes = customizations.Values
            .Where(c => !string.IsNullOrWhiteSpace(c.SelectedTitleCode))
            .Select(c => c.SelectedTitleCode!)
            .Distinct()
            .ToList();

        var titleNames = titleCodes.Count == 0
            ? new Dictionary<string, string>()
            : await _db.ProfileTitles
                .AsNoTracking()
                .Where(t => titleCodes.Contains(t.Code))
                .ToDictionaryAsync(t => t.Code, t => t.Name, ct);

        var streaks = await _streakService.GetEffectiveManyAsync(stats.Values.ToList(), ct);

        return friendships.Select(f =>
        {
            var otherId = f.GetOtherUserId(currentUserId);
            customizations.TryGetValue(otherId, out var cust);
            stats.TryGetValue(otherId, out var st);
            avatars.TryGetValue(otherId, out var av);

            string username = cust?.Username ?? $"learner_{otherId.ToString("N")[..8]}";
            string displayName = users.GetValueOrDefault(otherId, username);
            string? titleName = cust?.SelectedTitleCode is not null ? titleNames.GetValueOrDefault(cust.SelectedTitleCode) : null;
            bool showStreak = cust?.ShowStreakOnProfile ?? true;

            return new FriendSummaryDto(
                UserId: otherId,
                DisplayName: displayName,
                Username: username,
                TitleName: titleName,
                TotalXp: st?.TotalXp ?? 0,
                CurrentStreak: showStreak ? streaks.GetValueOrDefault(otherId) : null,
                Avatar: av is not null ? ToConfigDto(av) : AvatarDefaults.For(otherId),
                FriendsSinceUtc: f.AcceptedAtUtc ?? f.UpdatedAt);
        }).ToList();
    }

    public async Task<IReadOnlyList<FriendSuggestionDto>> GetSuggestionsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        if (await _ageGuard.IsRestrictedAsync(currentUserId, ct)) return [];

        var mine = await _db.Friendships.AsNoTracking()
            .Where(f => f.UserAId == currentUserId || f.UserBId == currentUserId)
            .ToListAsync(ct);

        // Đã là bạn, đang chờ hoặc đã chặn đều không gợi ý lại
        var excluded = mine.Select(f => f.GetOtherUserId(currentUserId)).ToHashSet();
        excluded.Add(currentUserId);
        var friends = mine.Where(f => f.Status == FriendshipStatus.Accepted)
            .Select(f => f.GetOtherUserId(currentUserId)).ToList();
        if (friends.Count == 0) return [];

        var theirs = await _db.Friendships.AsNoTracking()
            .Where(f => f.Status == FriendshipStatus.Accepted &&
                        (friends.Contains(f.UserAId) || friends.Contains(f.UserBId)))
            .ToListAsync(ct);

        var mutual = theirs
            .SelectMany(f => new[] { (Friend: f.UserAId, Other: f.UserBId), (Friend: f.UserBId, Other: f.UserAId) })
            .Where(p => friends.Contains(p.Friend) && !excluded.Contains(p.Other))
            .GroupBy(p => p.Other)
            .ToDictionary(g => g.Key, g => g.Select(p => p.Friend).Distinct().Count());
        if (mutual.Count == 0) return [];

        var candidateIds = mutual.Keys.ToList();
        var restricted = _ageGuard.RestrictedUserIds();
        var profiles = await _db.UserProfileCustomizations.AsNoTracking()
            .Where(c => candidateIds.Contains(c.UserId) &&
                        c.Visibility == ProfileVisibility.Public &&
                        !restricted.Contains(c.UserId))
            .ToListAsync(ct);

        var top = profiles.OrderByDescending(c => mutual[c.UserId]).ThenBy(c => c.Username).Take(10).ToList();
        var ids = top.Select(c => c.UserId).ToList();
        var names = await _db.Users.AsNoTracking()
            .Where(u => ids.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
        var avatars = await _db.UserAvatars.AsNoTracking()
            .Where(a => ids.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        return top.Where(c => names.ContainsKey(c.UserId))
            .Select(c => new FriendSuggestionDto(
                c.UserId, names[c.UserId], c.Username,
                avatars.TryGetValue(c.UserId, out var av) ? ToConfigDto(av) : AvatarDefaults.For(c.UserId),
                mutual[c.UserId]))
            .ToList();
    }

    public async Task<IReadOnlyList<FriendRequestDto>> GetPendingRequestsAsync(Guid currentUserId, CancellationToken ct = default)
    {
        var restrictedIds = _ageGuard.RestrictedUserIds();
        var pending = await _db.Friendships
            .AsNoTracking()
            .Where(f => (f.UserAId == currentUserId || f.UserBId == currentUserId) &&
                        !restrictedIds.Contains(f.UserAId == currentUserId ? f.UserBId : f.UserAId) &&
                        f.Status == FriendshipStatus.Pending)
            .OrderByDescending(f => f.UpdatedAt)
            .ToListAsync(ct);

        if (pending.Count == 0)
        {
            return Array.Empty<FriendRequestDto>();
        }

        var otherIds = pending.Select(f => f.GetOtherUserId(currentUserId)).Distinct().ToList();

        var users = await _db.Users
            .AsNoTracking()
            .Where(u => otherIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);

        var customizations = await _db.UserProfileCustomizations
            .AsNoTracking()
            .Where(c => otherIds.Contains(c.UserId))
            .ToDictionaryAsync(c => c.UserId, ct);

        var avatars = await _db.UserAvatars
            .AsNoTracking()
            .Where(a => otherIds.Contains(a.UserId))
            .ToDictionaryAsync(a => a.UserId, ct);

        return pending.Select(f =>
        {
            var otherId = f.GetOtherUserId(currentUserId);
            customizations.TryGetValue(otherId, out var cust);
            avatars.TryGetValue(otherId, out var av);
            string username = cust?.Username ?? $"learner_{otherId.ToString("N")[..8]}";

            return new FriendRequestDto(
                FriendshipId: f.Id,
                OtherUserId: otherId,
                DisplayName: users.GetValueOrDefault(otherId, username),
                Username: username,
                Avatar: av is not null ? ToConfigDto(av) : AvatarDefaults.For(otherId),
                IsIncoming: f.RequesterId != currentUserId,
                CreatedAtUtc: f.UpdatedAt);
        }).ToList();
    }

    public async Task<Result<FriendRequestDto>> SendFriendRequestAsync(
        Guid currentUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        if (currentUserId == targetUserId)
        {
            return Result<FriendRequestDto>.Failure("SELF_ACTION", "Không thể tự gửi lời mời kết bạn cho chính mình.");
        }

        var targetUser = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct);
        // Không nói rõ lý do là tuổi, để người lạ không dò được ai là trẻ em
        if (targetUser is null || await _ageGuard.IsRestrictedAsync(targetUserId, ct))
        {
            return Result<FriendRequestDto>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, targetUserId);
        var existing = await _db.Friendships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

        if (existing is { IsDeleted: false, Status: FriendshipStatus.Blocked })
            return Result<FriendRequestDto>.Failure("USER_NOT_FOUND", "Không thể gửi lời mời kết bạn cho người dùng này.");
        if (await _restrictions.IsRestrictedAsync(currentUserId, RestrictedBehavior.Friendships, ct)
            || await _restrictions.IsRestrictedAsync(targetUserId, RestrictedBehavior.Friendships, ct))
            return Result<FriendRequestDto>.Failure(UserRestrictionService.ErrorCode, UserRestrictionService.Message);

        var now = _clock.UtcNow;

        if (existing is not null && !existing.IsDeleted)
        {
            if (existing.Status == FriendshipStatus.Accepted)
            {
                return Result<FriendRequestDto>.Failure("ALREADY_FRIENDS", "Hai bạn đã là bạn bè.");
            }

            if (existing.RequesterId == currentUserId)
            {
                return Result<FriendRequestDto>.Failure("REQUEST_ALREADY_SENT", "Bạn đã gửi lời mời kết bạn cho người này rồi.");
            }

            // Đối phương đã gửi lời mời trước -> tự động chấp nhận luôn
            existing.Status = FriendshipStatus.Accepted;
            existing.AcceptedAtUtc = now;
            existing.MarkUpdated(now);
            await _db.SaveChangesAsync(ct);
            await NotifyAcceptedAsync(targetUserId, currentUserId, ct);

            return Result<FriendRequestDto>.Success(await BuildRequestDtoAsync(existing, currentUserId, targetUser.DisplayName, ct));
        }

        if (existing is not null && existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.RequesterId = currentUserId;
            existing.BlockedByUserId = null;
            existing.Status = FriendshipStatus.Pending;
            existing.AcceptedAtUtc = null;
            existing.MarkUpdated(now);
            await _db.SaveChangesAsync(ct);
            await NotifyRequestAsync(currentUserId, targetUserId, ct);

            return Result<FriendRequestDto>.Success(await BuildRequestDtoAsync(existing, currentUserId, targetUser.DisplayName, ct));
        }

        var friendship = new Friendship
        {
            UserAId = userA,
            UserBId = userB,
            RequesterId = currentUserId,
            Status = FriendshipStatus.Pending,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.Friendships.Add(friendship);
        await _db.SaveChangesAsync(ct);
        await NotifyRequestAsync(currentUserId, targetUserId, ct);

        return Result<FriendRequestDto>.Success(await BuildRequestDtoAsync(friendship, currentUserId, targetUser.DisplayName, ct));
    }

    public async Task<Result<bool>> RespondFriendRequestAsync(
        Guid currentUserId,
        Guid friendshipId,
        bool accept,
        CancellationToken ct = default)
    {
        var friendship = await _db.Friendships.FirstOrDefaultAsync(f => f.Id == friendshipId, ct);
        if (friendship is null || friendship.Status != FriendshipStatus.Pending)
        {
            return Result<bool>.Failure("REQUEST_NOT_FOUND", "Lời mời kết bạn không tồn tại hoặc đã được xử lý.");
        }

        // Chống IDOR: chỉ người thuộc cặp quan hệ mới được thao tác
        if (friendship.UserAId != currentUserId && friendship.UserBId != currentUserId)
        {
            return Result<bool>.Failure("FORBIDDEN", "Bạn không có quyền xử lý lời mời kết bạn này.");
        }

        // Chống IDOR: người gửi không được tự chấp nhận lời mời của chính mình
        if (friendship.RequesterId == currentUserId)
        {
            return Result<bool>.Failure("FORBIDDEN", "Bạn không thể tự phản hồi lời mời do chính mình gửi.");
        }

        if (accept && await _ageGuard.IsRestrictedAsync(friendship.RequesterId, ct))
        {
            return Result<bool>.Failure("REQUEST_NOT_FOUND", "Lời mời kết bạn không tồn tại hoặc đã được xử lý.");
        }

        if (accept && (await _restrictions.IsRestrictedAsync(currentUserId, RestrictedBehavior.Friendships, ct)
            || await _restrictions.IsRestrictedAsync(friendship.RequesterId, RestrictedBehavior.Friendships, ct)))
            return Result<bool>.Failure(UserRestrictionService.ErrorCode, UserRestrictionService.Message);

        var now = _clock.UtcNow;
        if (accept)
        {
            friendship.Status = FriendshipStatus.Accepted;
            friendship.AcceptedAtUtc = now;
            friendship.MarkUpdated(now);
        }
        else
        {
            friendship.SoftDelete(now);
        }

        await _db.SaveChangesAsync(ct);
        if (accept) await NotifyAcceptedAsync(friendship.RequesterId, currentUserId, ct);
        return Result<bool>.Success(accept);
    }

    private async Task NotifyRequestAsync(Guid fromUserId, Guid toUserId, CancellationToken ct) =>
        await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
            toUserId, NotificationCategory.FriendRequest, await NameOfAsync(fromUserId, ct)), ct);

    private async Task NotifyAcceptedAsync(Guid requesterId, Guid accepterId, CancellationToken ct) =>
        await _notifications.TryDispatchAsync(new NotificationDispatchRequest(
            requesterId, NotificationCategory.FriendRequest,
            Title: "Bạn có thêm một người bạn",
            Body: $"{await NameOfAsync(accepterId, ct)} đã đồng ý kết bạn với bạn."), ct);

    private async Task<string> NameOfAsync(Guid userId, CancellationToken ct) =>
        await _db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync(ct) ?? "Một người bạn";

    public async Task<Result<bool>> CancelOrRemoveFriendshipAsync(
        Guid currentUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, targetUserId);
        var friendship = await _db.Friendships.FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

        if (friendship is null || friendship.Status == FriendshipStatus.Blocked)
        {
            return Result<bool>.Failure("FRIENDSHIP_NOT_FOUND", "Không tìm thấy quan hệ bạn bè hoặc lời mời.");
        }

        friendship.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> ToggleFollowAsync(
        Guid currentUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        if (currentUserId == targetUserId)
        {
            return Result<bool>.Failure("SELF_ACTION", "Không thể tự theo dõi chính mình.");
        }

        bool targetExists = await _db.Users.AsNoTracking().AnyAsync(u => u.Id == targetUserId, ct);
        if (!targetExists)
        {
            return Result<bool>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, targetUserId);
        bool isBlocked = await _db.Friendships
            .AsNoTracking()
            .AnyAsync(f => f.UserAId == userA && f.UserBId == userB && f.Status == FriendshipStatus.Blocked, ct);

        if (isBlocked)
        {
            return Result<bool>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var now = _clock.UtcNow;
        var existing = await _db.Follows
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.FollowerId == currentUserId && f.FolloweeId == targetUserId, ct);

        if (existing is not null && !existing.IsDeleted)
        {
            existing.SoftDelete(now);
            await _db.SaveChangesAsync(ct);
            return Result<bool>.Success(false);
        }

        if (await _ageGuard.IsRestrictedAsync(targetUserId, ct))
        {
            return Result<bool>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        if (existing is not null && existing.IsDeleted)
        {
            existing.IsDeleted = false;
            existing.MarkUpdated(now);
            await _db.SaveChangesAsync(ct);
            return Result<bool>.Success(true);
        }

        _db.Follows.Add(new Follow
        {
            FollowerId = currentUserId,
            FolloweeId = targetUserId,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> BlockUserAsync(
        Guid currentUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        if (currentUserId == targetUserId)
        {
            return Result<bool>.Failure("SELF_ACTION", "Không thể tự chặn chính mình.");
        }

        bool targetExists = await _db.Users.AsNoTracking().AnyAsync(u => u.Id == targetUserId, ct);
        if (!targetExists)
        {
            return Result<bool>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var now = _clock.UtcNow;
        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, targetUserId);
        var existing = await _db.Friendships
            .IgnoreQueryFilters()
            .FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

        if (existing is not null)
        {
            existing.IsDeleted = false;
            existing.Status = FriendshipStatus.Blocked;
            existing.BlockedByUserId = currentUserId;
            existing.AcceptedAtUtc = null;
            existing.MarkUpdated(now);
        }
        else
        {
            _db.Friendships.Add(new Friendship
            {
                UserAId = userA,
                UserBId = userB,
                RequesterId = currentUserId,
                BlockedByUserId = currentUserId,
                Status = FriendshipStatus.Blocked,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        // Hủy theo dõi cả 2 chiều khi chặn
        var follows = await _db.Follows
            .Where(f => (f.FollowerId == currentUserId && f.FolloweeId == targetUserId) ||
                        (f.FollowerId == targetUserId && f.FolloweeId == currentUserId))
            .ToListAsync(ct);

        foreach (var follow in follows)
        {
            follow.SoftDelete(now);
        }

        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<bool>> UnblockUserAsync(
        Guid currentUserId,
        Guid targetUserId,
        CancellationToken ct = default)
    {
        var (userA, userB) = SocialPrivacyPolicy.NormalizePair(currentUserId, targetUserId);
        var friendship = await _db.Friendships.FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);

        if (friendship is null || friendship.Status != FriendshipStatus.Blocked)
        {
            return Result<bool>.Failure("NOT_BLOCKED", "Bạn chưa chặn người dùng này.");
        }

        // Chống IDOR: người bị chặn không được tự bỏ chặn mình
        if (friendship.BlockedByUserId != currentUserId)
        {
            return Result<bool>.Failure("FORBIDDEN", "Bạn không có quyền bỏ chặn quan hệ này.");
        }

        friendship.SoftDelete(_clock.UtcNow);
        await _db.SaveChangesAsync(ct);
        return Result<bool>.Success(true);
    }

    public async Task<Result<Guid>> ReportUserAsync(
        Guid currentUserId,
        CreateUserReportRequest request,
        CancellationToken ct = default)
    {
        if (currentUserId == request.ReportedUserId)
        {
            return Result<Guid>.Failure("SELF_ACTION", "Không thể tự báo cáo chính mình.");
        }

        bool targetExists = await _db.Users.AsNoTracking().AnyAsync(u => u.Id == request.ReportedUserId, ct);
        if (!targetExists)
        {
            return Result<Guid>.Failure("USER_NOT_FOUND", "Không tìm thấy người dùng.");
        }

        var cutoff = _clock.UtcNow.AddHours(-24);
        bool recentDuplicate = await _db.UserReports
            .AsNoTracking()
            .AnyAsync(r => r.ReporterUserId == currentUserId &&
                           r.ReportedUserId == request.ReportedUserId &&
                           r.Status == ReportStatus.Open &&
                           r.CreatedAt >= cutoff, ct);

        if (recentDuplicate)
        {
            return Result<Guid>.Failure("REPORT_DUPLICATE", "Bạn đã gửi báo cáo người dùng này trong 24 giờ qua. Hệ thống đang xem xét.");
        }

        var now = _clock.UtcNow;
        var report = new UserReport
        {
            ReporterUserId = currentUserId,
            ReportedUserId = request.ReportedUserId,
            Reason = request.Reason,
            Details = string.IsNullOrWhiteSpace(request.Details) ? null : request.Details.Trim(),
            Status = ReportStatus.Open,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.UserReports.Add(report);
        await _db.SaveChangesAsync(ct);
        return Result<Guid>.Success(report.Id);
    }

    public async Task<Result<PublicUserProfileDto>> GetPublicProfileByUsernameAsync(
        Guid viewerUserId,
        string username,
        CancellationToken ct = default)
    {
        string normalized = username?.Trim().ToLowerInvariant() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(normalized))
        {
            return Result<PublicUserProfileDto>.Failure("PROFILE_NOT_FOUND", "Không tìm thấy hồ sơ người dùng.");
        }

        var customization = await _db.UserProfileCustomizations
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.Username == normalized, ct);

        if (customization is null)
        {
            return Result<PublicUserProfileDto>.Failure("PROFILE_NOT_FOUND", "Không tìm thấy hồ sơ người dùng.");
        }

        Guid targetUserId = customization.UserId;
        Friendship? friendship = null;
        if (viewerUserId != targetUserId)
        {
            var (userA, userB) = SocialPrivacyPolicy.NormalizePair(viewerUserId, targetUserId);
            friendship = await _db.Friendships
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.UserAId == userA && f.UserBId == userB, ct);
        }

        bool isBlocked = friendship?.Status == FriendshipStatus.Blocked;
        bool isFriend = friendship?.Status == FriendshipStatus.Accepted;
        bool hasPending = friendship?.Status == FriendshipStatus.Pending;

        bool canView = SocialPrivacyPolicy.CanViewProfile(
            viewerUserId,
            targetUserId,
            customization.Visibility,
            isBlocked,
            isFriend);

        if (canView && viewerUserId != targetUserId)
        {
            canView = !await _ageGuard.IsRestrictedAsync(viewerUserId, ct) &&
                      !await _ageGuard.IsRestrictedAsync(targetUserId, ct);
        }

        if (!canView)
        {
            // Trả đồng nhất PROFILE_NOT_FOUND (404) để không lộ trạng thái riêng tư hay bị chặn
            return Result<PublicUserProfileDto>.Failure("PROFILE_NOT_FOUND", "Không tìm thấy hồ sơ người dùng.");
        }

        var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == targetUserId, ct);
        if (user is null)
        {
            return Result<PublicUserProfileDto>.Failure("PROFILE_NOT_FOUND", "Không tìm thấy hồ sơ người dùng.");
        }

        var stats = await _db.UserProfileStats.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == targetUserId, ct);
        var avatar = await _db.UserAvatars.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == targetUserId, ct);

        int completedLessons = await _db.LessonAttempts
            .AsNoTracking()
            .Where(a => a.UserId == targetUserId && a.IsPassed)
            .Select(a => a.LessonId)
            .Distinct()
            .CountAsync(ct);

        string? titleName = null;
        if (!string.IsNullOrWhiteSpace(customization.SelectedTitleCode))
        {
            titleName = await _db.ProfileTitles
                .AsNoTracking()
                .Where(t => t.Code == customization.SelectedTitleCode)
                .Select(t => t.Name)
                .FirstOrDefaultAsync(ct);
        }

        var showcasedIds = ParseGuidList(customization.ShowcasedAchievementIdsJson);
        var showcasedBadges = showcasedIds.Count == 0
            ? new List<ShowcasedBadgeDto>()
            : await _db.UserAchievements
                .AsNoTracking()
                .Include(ua => ua.Achievement)
                .Where(ua => ua.UserId == targetUserId && showcasedIds.Contains(ua.AchievementId) && ua.Achievement != null)
                .Select(ua => new ShowcasedBadgeDto(
                    ua.AchievementId,
                    ua.Achievement!.Code,
                    ua.Achievement.Title,
                    ua.Achievement.IconName))
                .ToListAsync(ct);

        int followersCount = await _db.Follows.AsNoTracking().CountAsync(f => f.FolloweeId == targetUserId, ct);
        int followingCount = await _db.Follows.AsNoTracking().CountAsync(f => f.FollowerId == targetUserId, ct);
        bool isFollowing = viewerUserId != targetUserId &&
                           await _db.Follows.AsNoTracking().AnyAsync(f => f.FollowerId == viewerUserId && f.FolloweeId == targetUserId, ct);

        int totalXp = stats?.TotalXp ?? 0;
        bool revealStreak = viewerUserId == targetUserId || customization.ShowStreakOnProfile;

        return Result<PublicUserProfileDto>.Success(new PublicUserProfileDto(
            UserId: targetUserId,
            DisplayName: user.DisplayName,
            Username: customization.Username,
            TitleName: titleName,
            JoinedAtUtc: user.CreatedAt,
            TotalXp: totalXp,
            CurrentStreak: revealStreak ? await _streakService.GetEffectiveAsync(stats, ct) : null,
            CompletedLessonsCount: completedLessons,
            EstimatedCefrBand: ProfileContentFilter.EstimateCefrBand(totalXp),
            Avatar: avatar is not null ? ToConfigDto(avatar) : AvatarDefaults.For(targetUserId),
            ShowcasedBadges: showcasedBadges,
            IsFriend: isFriend,
            HasPendingRequest: hasPending,
            IsFollowing: isFollowing,
            FollowersCount: followersCount,
            FollowingCount: followingCount));
    }

    private async Task<UserProfileCustomization> GetOrCreateCustomizationAsync(Guid userId, CancellationToken ct)
    {
        var existing = await _db.UserProfileCustomizations.FirstOrDefaultAsync(c => c.UserId == userId, ct);
        if (existing is not null) return existing;

        var now = _clock.UtcNow;
        string username = $"learner_{userId.ToString("N")[..8]}";
        string friendCode = ProfileContentFilter.GenerateFriendCode();

        for (int attempt = 0; attempt < 5; attempt++)
        {
            bool exists = await _db.UserProfileCustomizations.AsNoTracking().AnyAsync(c => c.FriendCode == friendCode, ct);
            if (!exists) break;
            friendCode = ProfileContentFilter.GenerateFriendCode();
        }

        var created = new UserProfileCustomization
        {
            UserId = userId,
            Username = username,
            FriendCode = friendCode,
            SelectedTitleCode = "title_learner",
            ShowcasedAchievementIdsJson = "[]",
            Visibility = ProfileVisibility.Private,
            ShowStreakOnProfile = true,
            ShowActivityOnFeed = false,
            CreatedAt = now,
            UpdatedAt = now
        };
        _db.UserProfileCustomizations.Add(created);
        await _db.SaveChangesAsync(ct);
        return created;
    }

    private async Task<FriendRequestDto> BuildRequestDtoAsync(
        Friendship friendship,
        Guid currentUserId,
        string otherDisplayName,
        CancellationToken ct)
    {
        var otherId = friendship.GetOtherUserId(currentUserId);
        var cust = await _db.UserProfileCustomizations.AsNoTracking().FirstOrDefaultAsync(c => c.UserId == otherId, ct);
        var av = await _db.UserAvatars.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == otherId, ct);

        return new FriendRequestDto(
            FriendshipId: friendship.Id,
            OtherUserId: otherId,
            DisplayName: otherDisplayName,
            Username: cust?.Username ?? $"learner_{otherId.ToString("N")[..8]}",
            Avatar: av is not null ? ToConfigDto(av) : AvatarDefaults.For(otherId),
            IsIncoming: friendship.RequesterId != currentUserId,
            CreatedAtUtc: friendship.UpdatedAt);
    }

    private static AvatarConfigDto ToConfigDto(UserAvatar a) => new(
        a.BackgroundCode,
        a.BodyCode,
        a.FaceCode,
        a.HairCode,
        a.HatCode,
        a.AccessoryCode,
        a.FrameCode);

    private static List<Guid> ParseGuidList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new List<Guid>();
        try
        {
            return JsonSerializer.Deserialize<List<Guid>>(json) ?? new List<Guid>();
        }
        catch
        {
            return new List<Guid>();
        }
    }
}
