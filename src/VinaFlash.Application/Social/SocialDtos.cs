using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Social;

public sealed record PrivacySettingsDto(
    ProfileVisibility Visibility,
    bool ShowStreakOnProfile,
    bool ShowActivityOnFeed);

public sealed record FriendSummaryDto(
    Guid UserId,
    string DisplayName,
    string Username,
    string? TitleName,
    int TotalXp,
    int? CurrentStreak,
    AvatarConfigDto Avatar,
    DateTime FriendsSinceUtc);

public sealed record FriendRequestDto(
    Guid FriendshipId,
    Guid OtherUserId,
    string DisplayName,
    string Username,
    AvatarConfigDto Avatar,
    bool IsIncoming,
    DateTime CreatedAtUtc);

/// <summary>
/// Kết quả tìm kiếm người dùng (chỉ theo username hoặc mã kết bạn - KHÔNG BAO GIỜ trả về Email).
/// </summary>
public sealed record UserSearchResultDto(
    Guid UserId,
    string DisplayName,
    string Username,
    string? TitleName,
    AvatarConfigDto Avatar,
    FriendshipStatus? RelationshipStatus,
    bool IsIncomingRequest,
    bool IsFollowing);

public sealed record FriendSuggestionDto(
    Guid UserId,
    string DisplayName,
    string Username,
    AvatarConfigDto Avatar,
    int MutualFriends);

public sealed record PublicUserProfileDto(
    Guid UserId,
    string DisplayName,
    string Username,
    string? TitleName,
    DateTime JoinedAtUtc,
    int TotalXp,
    int? CurrentStreak,
    int CompletedLessonsCount,
    string EstimatedCefrBand,
    AvatarConfigDto Avatar,
    IReadOnlyList<ShowcasedBadgeDto> ShowcasedBadges,
    bool IsFriend,
    bool HasPendingRequest,
    bool IsFollowing,
    int FollowersCount,
    int FollowingCount);

public sealed record SendFriendRequestDto(Guid TargetUserId);

public sealed record RespondFriendRequestDto(bool Accept);

public sealed record ToggleFollowResponseDto(bool IsFollowing);

public sealed record CreateUserReportRequest(
    Guid ReportedUserId,
    ReportReason Reason,
    string? Details);

public interface ISocialService
{
    Task<PrivacySettingsDto> GetPrivacySettingsAsync(Guid userId, CancellationToken ct = default);
    Task<PrivacySettingsDto> UpdatePrivacySettingsAsync(Guid userId, PrivacySettingsDto settings, CancellationToken ct = default);

    Task<Result<IReadOnlyList<UserSearchResultDto>>> SearchUsersAsync(Guid currentUserId, string query, CancellationToken ct = default);
    Task<IReadOnlyList<FriendSummaryDto>> GetFriendsAsync(Guid currentUserId, CancellationToken ct = default);
    Task<IReadOnlyList<FriendRequestDto>> GetPendingRequestsAsync(Guid currentUserId, CancellationToken ct = default);

    /// <summary>Gợi ý theo bạn chung: chỉ hồ sơ công khai, không chặn, không dưới 16 tuổi.</summary>
    Task<IReadOnlyList<FriendSuggestionDto>> GetSuggestionsAsync(Guid currentUserId, CancellationToken ct = default);

    Task<Result<FriendRequestDto>> SendFriendRequestAsync(Guid currentUserId, Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> RespondFriendRequestAsync(Guid currentUserId, Guid friendshipId, bool accept, CancellationToken ct = default);
    Task<Result<bool>> CancelOrRemoveFriendshipAsync(Guid currentUserId, Guid targetUserId, CancellationToken ct = default);

    Task<Result<bool>> ToggleFollowAsync(Guid currentUserId, Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> BlockUserAsync(Guid currentUserId, Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> UnblockUserAsync(Guid currentUserId, Guid targetUserId, CancellationToken ct = default);
    Task<Result<Guid>> ReportUserAsync(Guid currentUserId, CreateUserReportRequest request, CancellationToken ct = default);

    Task<Result<PublicUserProfileDto>> GetPublicProfileByUsernameAsync(Guid viewerUserId, string username, CancellationToken ct = default);
}
