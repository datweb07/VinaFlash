using VinaFlash.Application.Payments;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Feed;
using VinaFlash.Application.Interfaces;
using VinaFlash.Application.League;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Personalization;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Quests;
using VinaFlash.Application.RichContent;
using VinaFlash.Application.Social;

namespace VinaFlash.Infrastructure.Local.Services;

/// <summary>
/// HTTP Client giao tiếp với VinaFlash.Api:
/// - Tự gắn JWT Bearer token
/// - Tự động xoay vòng (refresh) token khi sắp hết hạn hoặc gặp 401 và thử lại request 1 lần
/// - Đọc thông báo lỗi từ ProblemDetails / ValidationProblemDetails
/// </summary>
public sealed class VinaFlashApiClient : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IDateTimeProvider _clock;

    public VinaFlashApiClient(
        HttpClient httpClient,
        ITokenStorageService tokenStorage,
        IDateTimeProvider clock)
    {
        _httpClient = httpClient;
        _tokenStorage = tokenStorage;
        _clock = clock;
    }

    public Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default) =>
        SendAnonymousAsync<AuthResponse>(HttpMethod.Post, "/api/auth/register", request, ct);

    public Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default) =>
        SendAnonymousAsync<AuthResponse>(HttpMethod.Post, "/api/auth/login", request, ct);

    public Task<Result<AuthResponse>> SignInWithGoogleAsync(GoogleSignInRequest request, CancellationToken ct = default) =>
        SendAnonymousAsync<AuthResponse>(HttpMethod.Post, "/api/auth/google", request, ct);

    public Task<Result<AuthFeaturesDto>> GetAuthFeaturesAsync(CancellationToken ct = default) =>
        SendAnonymousAsync<AuthFeaturesDto>(HttpMethod.Get, "/api/auth/features", body: null, ct);

    public async Task<Result<bool>> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default) =>
        Done(await SendAnonymousAsync<object>(HttpMethod.Post, "/api/auth/forgot-password", request, ct).ConfigureAwait(false));

    public async Task<Result<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default) =>
        Done(await SendAnonymousAsync<object>(HttpMethod.Post, "/api/auth/reset-password", request, ct).ConfigureAwait(false));

    public Task<Result<AuthResponse>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<AuthResponse>(HttpMethod.Post, "/api/auth/change-password", request, expectBody: true, ct);

    public async Task<Result<bool>> LogoutEverywhereAsync(CancellationToken ct = default) =>
        Done(await SendAuthorizedAsync<object>(HttpMethod.Post, "/api/auth/logout-all", body: null, expectBody: false, ct).ConfigureAwait(false));

    public async Task<Result<bool>> MarkNotificationsReadAsync(CancellationToken ct = default) =>
        Done(await SendAuthorizedAsync<object>(HttpMethod.Post, "/api/notifications/read", body: null, expectBody: false, ct).ConfigureAwait(false));

    private static Result<bool> Done(Result<object> result) => result.IsSuccess
        ? Result<bool>.Success(true)
        : Result<bool>.Failure(result.ErrorCode ?? "ERROR", result.ErrorMessage ?? "Chưa thực hiện được.");

    public Task<Result<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default) =>
        SendAnonymousAsync<AuthResponse>(HttpMethod.Post, "/api/auth/refresh", new RefreshTokenRequest(refreshToken), ct);

    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        try
        {
            await SendAuthorizedAsync<object>(HttpMethod.Post, "/api/auth/logout", new LogoutRequest(refreshToken), expectBody: false, ct)
                .ConfigureAwait(false);
        }
        catch
        {
            // Bỏ qua lỗi mạng khi đăng xuất để luôn xóa phiên local
        }
    }

    public Task<Result<SyncPullResponse>> PullAsync(DateTime? sinceUtc, CancellationToken ct = default)
    {
        var path = sinceUtc.HasValue
            ? $"/api/sync/pull?sinceUtc={Uri.EscapeDataString(sinceUtc.Value.ToUniversalTime().ToString("O"))}"
            : "/api/sync/pull";

        return SendAuthorizedAsync<SyncPullResponse>(HttpMethod.Get, path, body: null, expectBody: true, ct);
    }

    public Task<Result<SyncPushResponse>> PushAsync(SyncPushRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<SyncPushResponse>(HttpMethod.Post, "/api/sync/push", request, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Learner.LearnerSyncResponse>> SyncLearnerAsync(VinaFlash.Application.Learner.LearnerSyncRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Learner.LearnerSyncResponse>(HttpMethod.Post, "/api/learner/sync", request, expectBody: true, ct);

    public Task<Result<IReadOnlyList<CourseSummaryDto>>> GetCoursesAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<CourseSummaryDto>>(HttpMethod.Get, "/api/courses", body: null, expectBody: true, ct);

    public async Task<Result<CourseBundleDto?>> GetCourseBundleAsync(Guid courseId, string? ifNoneMatchETag = null, CancellationToken ct = default)
    {
        try
        {
            var accessToken = await EnsureFreshAccessTokenAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Result<CourseBundleDto?>.Failure("NOT_AUTHENTICATED", "Vui lòng đăng nhập để tải khóa học mới nhất.");
            }

            using var req = BuildRequest(HttpMethod.Get, $"/api/courses/{courseId}/bundle", body: null, accessToken);
            if (!string.IsNullOrWhiteSpace(ifNoneMatchETag))
            {
                req.Headers.TryAddWithoutValidation("If-None-Match", ifNoneMatchETag);
            }

            using var res = await _httpClient.SendAsync(req, ct).ConfigureAwait(false);
            if (res.StatusCode == HttpStatusCode.NotModified)
            {
                return Result<CourseBundleDto?>.Success(null);
            }

            return await ParseResponseAsync<CourseBundleDto?>(res, expectBody: true, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result<CourseBundleDto?>.Failure("NETWORK_ERROR", UserMessageMapper.FromException(ex, UserMessageMapper.Offline));
        }
    }

    public Task<Result<LessonAttemptResultDto>> SubmitLessonAttemptAsync(SubmitLessonAttemptRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<LessonAttemptResultDto>(HttpMethod.Post, "/api/progress/attempts", request, expectBody: true, ct);

    public Task<Result<UserProgressSummaryDto>> GetProgressSummaryAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<UserProgressSummaryDto>(HttpMethod.Get, "/api/progress/summary", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<AchievementProgressDto>>> GetAchievementsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<AchievementProgressDto>>(HttpMethod.Get, "/api/progress/achievements", body: null, expectBody: true, ct);

    public Task<Result<WeeklyLeaderboardDto>> GetWeeklyLeaderboardAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<WeeklyLeaderboardDto>(HttpMethod.Get, "/api/leaderboard/weekly", body: null, expectBody: true, ct);

    public Task<Result<UserProgressSummaryDto>> UpdateLearningPreferencesAsync(UpdateLearningPreferencesRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<UserProgressSummaryDto>(HttpMethod.Put, "/api/progress/preferences", request, expectBody: true, ct);

    public Task<Result<PlacementResultDto>> SubmitPlacementAsync(SubmitPlacementRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PlacementResultDto>(HttpMethod.Post, "/api/progress/placement", request, expectBody: true, ct);

    public async Task<Result<bool>> ResetPlacementAsync(Guid courseId, CancellationToken ct = default) =>
        Done(await SendAuthorizedAsync<object>(HttpMethod.Delete, $"/api/progress/placement/{courseId}", body: null, expectBody: false, ct).ConfigureAwait(false));

    public Task<Result<WalletDto>> GetWalletAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<WalletDto>(HttpMethod.Get, "/api/wallet", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<ShopItemDto>>> GetShopCatalogAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<ShopItemDto>>(HttpMethod.Get, "/api/shop", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<InventoryItemDto>>> GetInventoryAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<InventoryItemDto>>(HttpMethod.Get, "/api/wallet/inventory", body: null, expectBody: true, ct);

    public Task<Result<PurchaseShopItemResponse>> PurchaseShopItemAsync(PurchaseShopItemRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PurchaseShopItemResponse>(HttpMethod.Post, "/api/shop/purchase", request, expectBody: true, ct);

    public Task<Result<TopUpCatalogDto>> GetTopUpCatalogAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<TopUpCatalogDto>(HttpMethod.Get, "/api/payments/packages", body: null, expectBody: true, ct);

    public Task<Result<PaymentOrderDto>> CreatePaymentOrderAsync(CreatePaymentOrderRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PaymentOrderDto>(HttpMethod.Post, "/api/payments/orders", request, expectBody: true, ct);

    public Task<Result<PaymentOrderDto>> GetPaymentOrderAsync(Guid orderId, CancellationToken ct = default) =>
        SendAuthorizedAsync<PaymentOrderDto>(HttpMethod.Get, $"/api/payments/orders/{orderId}", body: null, expectBody: true, ct);

    public Task<Result<PaymentOrderDto>> CheckPaymentOrderAsync(Guid orderId, CancellationToken ct = default) =>
        SendAuthorizedAsync<PaymentOrderDto>(HttpMethod.Post, $"/api/payments/orders/{orderId}/check", body: null, expectBody: true, ct);

    public Task<Result<PaymentOrderDto>> CancelPaymentOrderAsync(Guid orderId, CancellationToken ct = default) =>
        SendAuthorizedAsync<PaymentOrderDto>(HttpMethod.Post, $"/api/payments/orders/{orderId}/cancel", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<PaymentOrderDto>>> GetPaymentHistoryAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<PaymentOrderDto>>(HttpMethod.Get, "/api/payments/orders", body: null, expectBody: true, ct);

    public Task<Result<PracticeOverviewDto>> GetPracticeOverviewAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<PracticeOverviewDto>(HttpMethod.Get, "/api/practice/overview", body: null, expectBody: true, ct);

    public Task<Result<PracticeSessionDto>> BuildPracticeSessionAsync(PracticeSessionRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PracticeSessionDto>(HttpMethod.Post, "/api/practice/session", request, expectBody: true, ct);

    public Task<Result<IReadOnlyList<MistakeItemDto>>> GetPracticeMistakesAsync(int limit = 50, CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<MistakeItemDto>>(HttpMethod.Get, $"/api/practice/mistakes?limit={Math.Clamp(limit, 1, 100)}", body: null, expectBody: true, ct);

    public Task<Result<SubmitPracticeResultDto>> SubmitPracticeSessionAsync(SubmitPracticeResultRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<SubmitPracticeResultDto>(HttpMethod.Post, "/api/practice/submit", request, expectBody: true, ct);

    public Task<Result<CharacterProfileDto>> GetMyCharacterProfileAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<CharacterProfileDto>(HttpMethod.Get, "/api/profile/me", body: null, expectBody: true, ct);

    public Task<Result<CharacterProfileDto>> UpdateMyCharacterProfileAsync(UpdateProfileCustomizationRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<CharacterProfileDto>(HttpMethod.Put, "/api/profile/me", request, expectBody: true, ct);

    public Task<Result<AvatarWardrobeDto>> GetAvatarWardrobeAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<AvatarWardrobeDto>(HttpMethod.Get, "/api/avatar/parts", body: null, expectBody: true, ct);

    public Task<Result<AvatarConfigDto>> UpdateMyAvatarAsync(UpdateAvatarRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<AvatarConfigDto>(HttpMethod.Put, "/api/avatar/me", request, expectBody: true, ct);

    public Task<Result<IReadOnlyList<Achievement2Dto>>> GetAchievementsV2Async(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<Achievement2Dto>>(HttpMethod.Get, "/api/achievements/v2", body: null, expectBody: true, ct);

    public Task<Result<ClaimRewardResponseDto>> ClaimAchievementRewardAsync(Guid achievementId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimRewardResponseDto>(HttpMethod.Post, $"/api/achievements/{achievementId}/claim", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<QuestProgressDto>>> GetQuestsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<QuestProgressDto>>(HttpMethod.Get, "/api/quests", body: null, expectBody: true, ct);

    public Task<Result<ClaimRewardResponseDto>> ClaimQuestRewardAsync(Guid questId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimRewardResponseDto>(HttpMethod.Post, $"/api/quests/{questId}/claim", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<FriendSummaryDto>>> GetFriendsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<FriendSummaryDto>>(HttpMethod.Get, "/api/friends", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<FriendSuggestionDto>>> GetFriendSuggestionsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<FriendSuggestionDto>>(HttpMethod.Get, "/api/friends/suggestions", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<FriendRequestDto>>> GetPendingFriendRequestsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<FriendRequestDto>>(HttpMethod.Get, "/api/friends/requests", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<UserSearchResultDto>>> SearchUsersAsync(string query, CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<UserSearchResultDto>>(HttpMethod.Get, $"/api/friends/search?q={Uri.EscapeDataString(query ?? string.Empty)}", body: null, expectBody: true, ct);

    public Task<Result<FriendRequestDto>> SendFriendRequestAsync(Guid targetUserId, CancellationToken ct = default) =>
        SendAuthorizedAsync<FriendRequestDto>(HttpMethod.Post, "/api/friends/requests", new SendFriendRequestDto(targetUserId), expectBody: true, ct);

    public async Task<Result<bool>> RespondFriendRequestAsync(Guid friendshipId, bool accept, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Post, $"/api/friends/requests/{friendshipId}/respond", new RespondFriendRequestDto(accept), expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(accept) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Không thể phản hồi lời mời.");
    }

    public async Task<Result<bool>> RemoveOrCancelFriendAsync(Guid targetUserId, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Delete, $"/api/friends/{targetUserId}", body: null, expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Không thể hủy kết bạn.");
    }

    public Task<Result<ToggleFollowResponseDto>> ToggleFollowAsync(Guid targetUserId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ToggleFollowResponseDto>(HttpMethod.Post, $"/api/friends/{targetUserId}/follow", body: null, expectBody: true, ct);

    public async Task<Result<bool>> BlockUserAsync(Guid targetUserId, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Post, $"/api/friends/{targetUserId}/block", body: null, expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Không thể chặn người dùng.");
    }

    public async Task<Result<bool>> UnblockUserAsync(Guid targetUserId, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Delete, $"/api/friends/{targetUserId}/block", body: null, expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Không thể bỏ chặn người dùng.");
    }

    public async Task<Result<bool>> ReportUserAsync(CreateUserReportRequest request, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Post, "/api/friends/reports", request, expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Không thể gửi báo cáo.");
    }

    public Task<Result<PrivacySettingsDto>> GetPrivacySettingsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacySettingsDto>(HttpMethod.Get, "/api/friends/privacy", body: null, expectBody: true, ct);

    public Task<Result<PrivacySettingsDto>> UpdatePrivacySettingsAsync(PrivacySettingsDto settings, CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacySettingsDto>(HttpMethod.Put, "/api/friends/privacy", settings, expectBody: true, ct);

    public Task<Result<PublicUserProfileDto>> GetPublicProfileByUsernameAsync(string username, CancellationToken ct = default) =>
        SendAuthorizedAsync<PublicUserProfileDto>(HttpMethod.Get, $"/api/profiles/{Uri.EscapeDataString(username ?? string.Empty)}", body: null, expectBody: true, ct);

    public Task<Result<FeedPageDto>> GetFeedAsync(string? cursor = null, int pageSize = 20, CancellationToken ct = default)
    {
        int clamped = Math.Clamp(pageSize, 1, 50);
        string path = string.IsNullOrWhiteSpace(cursor)
            ? $"/api/feed?pageSize={clamped}"
            : $"/api/feed?pageSize={clamped}&cursor={Uri.EscapeDataString(cursor)}";
        return SendAuthorizedAsync<FeedPageDto>(HttpMethod.Get, path, body: null, expectBody: true, ct);
    }

    public Task<Result<ToggleReactionResponse>> ToggleFeedReactionAsync(
        Guid eventId,
        VinaFlash.Domain.Enums.ReactionType reaction,
        CancellationToken ct = default) =>
        SendAuthorizedAsync<ToggleReactionResponse>(
            HttpMethod.Post,
            $"/api/feed/{eventId}/reactions",
            new ToggleReactionRequest(reaction),
            expectBody: true,
            ct);

    public Task<Result<IReadOnlyList<GiftCatalogItemDto>>> GetGiftCatalogAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<GiftCatalogItemDto>>(HttpMethod.Get, "/api/friends/gifts/catalog", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<GiftInboxItemDto>>> GetGiftInboxAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<GiftInboxItemDto>>(HttpMethod.Get, "/api/friends/gifts/inbox", body: null, expectBody: true, ct);

    public Task<Result<GiftInboxItemDto>> SendGiftAsync(SendGiftRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<GiftInboxItemDto>(HttpMethod.Post, "/api/friends/gifts/send", request, expectBody: true, ct);

    public Task<Result<OpenGiftResponseDto>> OpenGiftAsync(Guid giftId, CancellationToken ct = default) =>
        SendAuthorizedAsync<OpenGiftResponseDto>(HttpMethod.Post, $"/api/friends/gifts/{giftId}/open", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<FriendStreakDto>>> GetFriendStreaksAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<FriendStreakDto>>(HttpMethod.Get, "/api/friends/streaks", body: null, expectBody: true, ct);

    public Task<Result<NudgeFriendResponseDto>> NudgeFriendAsync(Guid friendUserId, CancellationToken ct = default) =>
        SendAuthorizedAsync<NudgeFriendResponseDto>(HttpMethod.Post, $"/api/friends/streaks/{friendUserId}/nudge", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<FriendsQuestDto>>> GetActiveFriendsQuestsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<FriendsQuestDto>>(HttpMethod.Get, "/api/friends/quests", body: null, expectBody: true, ct);

    public Task<Result<FriendsQuestDto>> StartWeeklyFriendsQuestAsync(Guid friendUserId, CancellationToken ct = default) =>
        SendAuthorizedAsync<FriendsQuestDto>(HttpMethod.Post, $"/api/friends/quests/{friendUserId}/start", body: null, expectBody: true, ct);

    public Task<Result<ClaimFriendsQuestResponseDto>> ClaimFriendsQuestAsync(Guid questId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimFriendsQuestResponseDto>(HttpMethod.Post, $"/api/friends/quests/{questId}/claim", body: null, expectBody: true, ct);

    public Task<Result<ActiveEventsOverviewDto>> GetActiveSeasonalEventsAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<ActiveEventsOverviewDto>(HttpMethod.Get, "/api/events/active", body: null, expectBody: true, ct);

    public Task<Result<SeasonalEventDetailDto>> GetSeasonalEventDetailAsync(Guid eventId, CancellationToken ct = default) =>
        SendAuthorizedAsync<SeasonalEventDetailDto>(HttpMethod.Get, $"/api/events/{eventId}", body: null, expectBody: true, ct);

    public Task<Result<ClaimEventRewardResponseDto>> ClaimEventTaskAsync(Guid eventId, Guid taskId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimEventRewardResponseDto>(HttpMethod.Post, $"/api/events/{eventId}/tasks/{taskId}/claim", body: null, expectBody: true, ct);

    public Task<Result<ClaimEventRewardResponseDto>> ClaimEventTierAsync(Guid eventId, int tierOrder, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimEventRewardResponseDto>(HttpMethod.Post, $"/api/events/{eventId}/tiers/{tierOrder}/claim", body: null, expectBody: true, ct);

    public Task<Result<PurchaseEventShopItemResponseDto>> PurchaseEventShopItemAsync(Guid eventId, PurchaseEventShopItemRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PurchaseEventShopItemResponseDto>(HttpMethod.Post, $"/api/events/{eventId}/shop/purchase", request, expectBody: true, ct);

    public Task<Result<ClaimEventRewardResponseDto>> ClaimEventDailyGiftAsync(Guid eventId, int step, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimEventRewardResponseDto>(HttpMethod.Post, $"/api/events/{eventId}/daily-gifts/{step}/claim", body: null, expectBody: true, ct);

    public Task<Result<LeagueOverviewDto>> GetMyLeagueOverviewAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<LeagueOverviewDto>(HttpMethod.Get, "/api/league/me", body: null, expectBody: true, ct);

    public Task<Result<ClaimLeagueRewardResponseDto>> ClaimLeagueRewardAsync(Guid leagueMemberId, CancellationToken ct = default) =>
        SendAuthorizedAsync<ClaimLeagueRewardResponseDto>(HttpMethod.Post, $"/api/league/rewards/{leagueMemberId}/claim", body: null, expectBody: true, ct);

    public Task<Result<ScopedLeaderboardDto>> GetScopedLeaderboardAsync(VinaFlash.Domain.Enums.LeaderboardScope scope, int limit = 50, CancellationToken ct = default) =>
        SendAuthorizedAsync<ScopedLeaderboardDto>(HttpMethod.Get, $"/api/leaderboards?scope={scope}&limit={Math.Clamp(limit, 5, 100)}", body: null, expectBody: true, ct);

    public Task<Result<PersonalizedDashboardDto>> GetPersonalizationDashboardAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<PersonalizedDashboardDto>(HttpMethod.Get, "/api/personalization/dashboard", body: null, expectBody: true, ct);

    public Task<Result<UserLearningGoalDto>> UpdateLearningGoalAsync(UpdateLearningGoalRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<UserLearningGoalDto>(HttpMethod.Put, "/api/personalization/goal", request, expectBody: true, ct);

    public Task<Result<IReadOnlyList<AdaptivePlacementQuestionDto>>> GetAdaptivePlacementBankAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<AdaptivePlacementQuestionDto>>(HttpMethod.Get, "/api/personalization/placement-bank", body: null, expectBody: true, ct);

    public Task<Result<AdaptivePlacementResultDto>> SubmitAdaptivePlacementAsync(SubmitAdaptivePlacementRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<AdaptivePlacementResultDto>(HttpMethod.Post, "/api/personalization/placement-submit", request, expectBody: true, ct);

    public Task<Result<IReadOnlyList<StoryReadingSummaryDto>>> GetStoriesAsync(VinaFlash.Domain.Enums.CefrLevel? level = null, CancellationToken ct = default)
    {
        string path = level.HasValue ? $"/api/content/stories?level={level.Value}" : "/api/content/stories";
        return SendAuthorizedAsync<IReadOnlyList<StoryReadingSummaryDto>>(HttpMethod.Get, path, body: null, expectBody: true, ct);
    }

    public Task<Result<StoryReadingDetailDto>> GetStoryDetailAsync(Guid storyId, CancellationToken ct = default) =>
        SendAuthorizedAsync<StoryReadingDetailDto>(HttpMethod.Get, $"/api/content/stories/{storyId}", body: null, expectBody: true, ct);

    public Task<Result<DictionaryLookupDto>> LookupDictionaryWordAsync(string word, CancellationToken ct = default) =>
        SendAuthorizedAsync<DictionaryLookupDto>(HttpMethod.Get, $"/api/content/dictionary?word={Uri.EscapeDataString(word ?? string.Empty)}", body: null, expectBody: true, ct);

    public Task<Result<DailySpotlightDto>> GetDailySpotlightAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<DailySpotlightDto>(HttpMethod.Get, "/api/content/daily-spotlight", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<OfflineContentPackDto>>> GetOfflineContentPacksAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<OfflineContentPackDto>>(HttpMethod.Get, "/api/content/offline-packs", body: null, expectBody: true, ct);

    public Task<Result<OfflineContentPackPayloadDto>> DownloadOfflineContentPackAsync(string packId, CancellationToken ct = default) =>
        SendAuthorizedAsync<OfflineContentPackPayloadDto>(HttpMethod.Get, $"/api/content/offline-packs/{Uri.EscapeDataString(packId ?? string.Empty)}/download", body: null, expectBody: true, ct);

    public Task<Result<NotificationPreferenceDto>> GetNotificationPreferencesAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<NotificationPreferenceDto>(HttpMethod.Get, "/api/notifications/preferences", body: null, expectBody: true, ct);

    public Task<Result<NotificationPreferenceDto>> UpdateNotificationPreferencesAsync(NotificationPreferenceDto request, CancellationToken ct = default) =>
        SendAuthorizedAsync<NotificationPreferenceDto>(HttpMethod.Put, "/api/notifications/preferences", request, expectBody: true, ct);

    public async Task<Result<bool>> RegisterDeviceTokenAsync(RegisterDeviceTokenRequest request, CancellationToken ct = default)
    {
        var res = await SendAuthorizedAsync<object>(HttpMethod.Post, "/api/notifications/devices", request, expectBody: false, ct).ConfigureAwait(false);
        return res.IsSuccess ? Result<bool>.Success(true) : Result<bool>.Failure(res.ErrorCode ?? "ERROR", res.ErrorMessage ?? "Chưa bật được thông báo trên máy này.");
    }

    public Task<Result<IReadOnlyList<NotificationHistoryItemDto>>> GetNotificationHistoryAsync(int limit = 30, CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<NotificationHistoryItemDto>>(HttpMethod.Get, $"/api/notifications/history?limit={Math.Clamp(limit, 1, 100)}", body: null, expectBody: true, ct);

    public async Task PingAsync(CancellationToken ct = default)
    {
        try
        {
            using var response = await _httpClient.GetAsync($"{GetBaseUrl().TrimEnd('/')}/health", ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or InvalidOperationException or UriFormatException)
        {
            // Mất mạng hay máy chủ chưa dậy: app vẫn dùng dữ liệu trong máy
        }
    }

    public Task<Result<UnitChestDto>> OpenUnitChestAsync(Guid unitId, CancellationToken ct = default) =>
        SendAuthorizedAsync<UnitChestDto>(HttpMethod.Post, $"/api/progress/units/{unitId}/chest", body: null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Energy.EnergyDto>> GetEnergyAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Energy.EnergyDto>(HttpMethod.Get, "/api/energy", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Energy.StartLessonResult>> StartEnergyLessonAsync(VinaFlash.Application.Energy.StartLessonRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Energy.StartLessonResult>(HttpMethod.Post, "/api/energy/start", request, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Energy.EnergyDto>> RefundEnergyLessonAsync(VinaFlash.Application.Energy.RefundLessonRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Energy.EnergyDto>(HttpMethod.Post, "/api/energy/refund", request, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Energy.EnergyDto>> BuyEnergyAsync(VinaFlash.Application.Energy.BuyEnergyRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Energy.EnergyDto>(HttpMethod.Post, "/api/energy/buy", request, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Energy.EnergyDto>> SyncEnergyAsync(VinaFlash.Application.Energy.SyncEnergyRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Energy.EnergyDto>(HttpMethod.Post, "/api/energy/sync", request, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.PlanCatalogDto>> GetPlansAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.PlanCatalogDto>(HttpMethod.Get, "/api/plans", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.Entitlements>> GetMyPlanAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.Entitlements>(HttpMethod.Get, "/api/plans/mine", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.PlanQuoteDto>> GetPlanQuoteAsync(Guid productId, CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.PlanQuoteDto>(HttpMethod.Get, $"/api/plans/{productId}/quote", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.Entitlements>> StartPlanTrialAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.Entitlements>(HttpMethod.Post, "/api/plans/trial", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.StreakRepairDto>> GetStreakRepairAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.StreakRepairDto>(HttpMethod.Get, "/api/plans/streak-repair", null, expectBody: true, ct);

    public Task<Result<VinaFlash.Application.Plans.StreakRepairDto>> RepairStreakAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<VinaFlash.Application.Plans.StreakRepairDto>(HttpMethod.Post, "/api/plans/streak-repair", null, expectBody: true, ct);

    public Task<Result<HomeDto>> GetHomeAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<HomeDto>(HttpMethod.Get, "/api/home", body: null, expectBody: true, ct);

    public Task<Result<StreakCalendarDto>> GetStreakCalendarAsync(int year, int month, CancellationToken ct = default) =>
        SendAuthorizedAsync<StreakCalendarDto>(HttpMethod.Get, $"/api/progress/streak-calendar?year={year}&month={month}", body: null, expectBody: true, ct);

    public Task<Result<AiTutorQuotaDto>> GetAiTutorStatusAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<AiTutorQuotaDto>(HttpMethod.Get, "/api/ai-tutor/status", body: null, expectBody: true, ct);

    public Task<Result<IReadOnlyList<AiTutorScenarioDto>>> GetAiTutorScenariosAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<IReadOnlyList<AiTutorScenarioDto>>(HttpMethod.Get, "/api/ai-tutor/scenarios", body: null, expectBody: true, ct);

    public Task<Result<AiTutorSessionDto>> StartAiTutorSessionAsync(StartAiTutorSessionRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync(HttpMethod.Post, "/api/ai-tutor/sessions", request, ct, ReadNamedAsync<AiTutorSessionDto>);

    public Task<Result<AiTutorTurnResponse>> SendAiTutorMessageAsync(Guid sessionId, SendAiTutorMessageRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync(HttpMethod.Post, $"/api/ai-tutor/sessions/{sessionId}/messages", request, ct, ReadNamedAsync<AiTutorTurnResponse>);

    public Task<Result<AiExplanationDto>> ExplainExerciseAsync(AiExplainRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync(HttpMethod.Post, "/api/ai-tutor/explain", request, ct, ReadNamedAsync<AiExplanationDto>);

    public Task<Result<AiReportReceiptDto>> ReportAiAsync(CreateAiReportRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync(HttpMethod.Post, "/api/ai-tutor/reports", request, ct, ReadNamedAsync<AiReportReceiptDto>);

    public Task<Result<AiTutorPracticeDrillDto>> GenerateAiTutorPracticeDrillAsync(Guid sessionId, CancellationToken ct = default) =>
        SendAuthorizedAsync<AiTutorPracticeDrillDto>(HttpMethod.Post, $"/api/ai-tutor/sessions/{sessionId}/practice-drill", body: null, expectBody: true, ct);

    public Task<Result<AiMemoryDto>> GetAiMemoryAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<AiMemoryDto>(HttpMethod.Get, "/api/ai-tutor/memory", body: null, expectBody: true, ct);

    public Task<Result<AiMemoryDto>> SetAiMemoryAsync(bool isOn, CancellationToken ct = default) =>
        SendAuthorizedAsync<AiMemoryDto>(HttpMethod.Put, "/api/ai-tutor/memory", new AiMemorySwitchRequest(isOn), expectBody: true, ct);

    public Task<Result<bool>> ForgetAiMemoryAsync(Guid? id, CancellationToken ct = default) =>
        SendAuthorizedAsync<bool>(HttpMethod.Delete, id is null ? "/api/ai-tutor/memory" : $"/api/ai-tutor/memory/{id}", body: null, expectBody: false, ct);

    /// <summary>Lâu hơn thời gian máy chủ chờ AI ở mô hình cuối cùng.</summary>
    private static readonly TimeSpan QuietStream = TimeSpan.FromSeconds(30);

    private bool _noStream;

    public async Task<Result<AiTutorTurnResponse>> StreamAiTutorMessageAsync(Guid sessionId, SendAiTutorMessageRequest request, Action<AiTutorStreamEvent> heard, CancellationToken ct = default)
    {
        if (!_noStream)
        {
            var streamed = await SendAuthorizedAsync(HttpMethod.Post, $"/api/ai-tutor/sessions/{sessionId}/messages/stream", request, ct,
                (response, token) => ReadStreamAsync(response, heard, token), HttpCompletionOption.ResponseHeadersRead).ConfigureAwait(false);
            // Máy chủ mới trả 404 kèm tên lỗi khi không thấy phiên; không có tên nghĩa là chưa có đường này
            if (streamed.ErrorCode is not ("HTTP_404" or "HTTP_405")) return streamed;
            _noStream = true;
        }

        var whole = await SendAiTutorMessageAsync(sessionId, request, ct).ConfigureAwait(false);
        if (whole is { IsSuccess: true, Value: { AssistantMessage: var reply } turn })
        {
            heard(new AiTutorStreamEvent(AiTutorStreamEvent.Open));
            heard(new AiTutorStreamEvent(AiTutorStreamEvent.Face, reply.Face ?? BongFace.Happy.Code()));
            int i = 0;
            foreach (string sentence in TutorReplyReader.Sentences(reply.Content)) heard(new AiTutorStreamEvent(AiTutorStreamEvent.Say, sentence, i++));
            heard(new AiTutorStreamEvent(AiTutorStreamEvent.Done, Turn: turn));
        }

        return whole;
    }

    private static async Task<Result<AiTutorTurnResponse>> ReadStreamAsync(HttpResponseMessage response, Action<AiTutorStreamEvent> heard, CancellationToken ct)
    {
        if (!response.IsSuccessStatusCode) return await ReadNamedAsync<AiTutorTurnResponse>(response, ct).ConfigureAwait(false);
        // Android chờ đọc ở tầng dưới nên hủy bằng mã hủy không đủ: phải đóng hẳn đường truyền
        // Đóng đúng lúc đang đọc dở thì Android ném lỗi, nên không làm trên luồng gọi hủy (là luồng giao diện)
        using var hangUp = ct.Register(() => _ = Task.Run(() => HangUp(response), CancellationToken.None));
        try
        {
            await using var body = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await foreach (string json in EventStreamReader.ReadAsync(body, QuietStream, ct).ConfigureAwait(false))
            {
                if (JsonSerializer.Deserialize<AiTutorStreamEvent>(json, JsonOptions) is not { } e) continue;
                heard(e);
                if (e.Type == AiTutorStreamEvent.Done && e.Turn is not null) return Result<AiTutorTurnResponse>.Success(e.Turn);
                if (e.Type == AiTutorStreamEvent.Error) return Result<AiTutorTurnResponse>.Failure(e.Code ?? StreamCut, e.Text ?? UserMessageMapper.Trouble);
            }
        }
        catch (Exception ex) when (ct.IsCancellationRequested || ex is IOException or TimeoutException or ObjectDisposedException or JsonException or HttpRequestException or OperationCanceledException)
        {
            ct.ThrowIfCancellationRequested();
            System.Diagnostics.Trace.WriteLine(ex);
        }

        return Result<AiTutorTurnResponse>.Failure(StreamCut, UserMessageMapper.Offline);
    }

    private static void HangUp(HttpResponseMessage response)
    {
        try
        {
            response.Dispose();
        }
        catch (Exception ex)
        {
            // Người dùng đã rời đi, đứt kiểu nào cũng được
            System.Diagnostics.Trace.WriteLine(ex);
        }
    }

    /// <summary>Đang nhận trả lời thì đứt mạng.</summary>
    public const string StreamCut = "AI_STREAM_CUT";

    /// <summary>Như thường, nhưng giữ tên lỗi máy chủ đặt (AI_CONSENT_REQUIRED…) để app biết phải làm gì tiếp.</summary>
    private static async Task<Result<T>> ReadNamedAsync<T>(HttpResponseMessage response, CancellationToken ct)
    {
        string? name = null;
        if (!response.IsSuccessStatusCode)
        {
            await response.Content.LoadIntoBufferAsync(ct).ConfigureAwait(false);
            try
            {
                using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false));
                if (doc.RootElement.TryGetProperty("title", out var title) && title.GetString() is { Length: > 0 } text && text.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c) || c == '_')) name = text;
            }
            catch (JsonException)
            {
                // Không phải ProblemDetails
            }
        }

        var result = await ParseResponseAsync<T>(response, expectBody: true, ct).ConfigureAwait(false);
        return name is null ? result : Result<T>.Failure(name, result.ErrorMessage ?? string.Empty);
    }

    public Task<Result<PrivacyPolicyDocumentDto>> GetPrivacyPolicyAsync(CancellationToken ct = default) =>
        SendAnonymousAsync<PrivacyPolicyDocumentDto>(HttpMethod.Get, "/api/privacy/policy", body: null, ct);

    public Task<Result<PrivacyComplianceStatusDto>> GetPrivacyStatusAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacyComplianceStatusDto>(HttpMethod.Get, "/api/privacy/status", body: null, expectBody: true, ct);

    public Task<Result<PrivacyComplianceStatusDto>> UpdatePrivacyConsentsAsync(UpdateConsentsRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacyComplianceStatusDto>(HttpMethod.Put, "/api/privacy/consents", request, expectBody: true, ct);

    public Task<Result<UserDataExportDto>> ExportMyPersonalDataAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<UserDataExportDto>(HttpMethod.Get, "/api/privacy/export", body: null, expectBody: true, ct);

    public Task<Result<PrivacyComplianceStatusDto>> RequestAccountDeletionAsync(RequestAccountDeletionRequest request, CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacyComplianceStatusDto>(HttpMethod.Post, "/api/privacy/delete-request", request, expectBody: true, ct);

    public Task<Result<PrivacyComplianceStatusDto>> CancelAccountDeletionAsync(CancellationToken ct = default) =>
        SendAuthorizedAsync<PrivacyComplianceStatusDto>(HttpMethod.Post, "/api/privacy/delete-cancel", body: null, expectBody: true, ct);

    private async Task<Result<T>> SendAnonymousAsync<T>(
        HttpMethod method,
        string relativePath,
        object? body,
        CancellationToken ct)
    {
        try
        {
            using var request = BuildRequest(method, relativePath, body, accessToken: null);
            using var response = await _httpClient.SendAsync(request, ct).ConfigureAwait(false);
            return await ParseResponseAsync<T>(response, expectBody: true, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result<T>.Failure("NETWORK_ERROR", UserMessageMapper.FromException(ex, UserMessageMapper.Offline));
        }
    }

    private Task<Result<T>> SendAuthorizedAsync<T>(HttpMethod method, string relativePath, object? body, bool expectBody, CancellationToken ct) =>
        SendAuthorizedAsync(method, relativePath, body, ct, (response, token) => ParseResponseAsync<T>(response, expectBody, token));

    private async Task<Result<T>> SendAuthorizedAsync<T>(
        HttpMethod method,
        string relativePath,
        object? body,
        CancellationToken ct,
        Func<HttpResponseMessage, CancellationToken, Task<Result<T>>> read,
        HttpCompletionOption until = HttpCompletionOption.ResponseContentRead)
    {
        try
        {
            var accessToken = await EnsureFreshAccessTokenAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Result<T>.Failure("NOT_AUTHENTICATED", "Bạn đăng nhập để đồng bộ nhé.");
            }

            using var firstRequest = BuildRequest(method, relativePath, body, accessToken);
            using var firstResponse = await _httpClient.SendAsync(firstRequest, until, ct).ConfigureAwait(false);

            // Nếu gặp 401 -> thử refresh token 1 lần rồi gọi lại
            if (firstResponse.StatusCode == HttpStatusCode.Unauthorized)
            {
                var renewal = await RenewSessionAsync(accessToken, ct).ConfigureAwait(false);
                // Rớt mạng hay máy chủ bận không phải là hết phiên: giữ đăng nhập để lần sau thử lại
                if (renewal == Renewal.Unreachable) return Result<T>.Failure("NETWORK_ERROR", UserMessageMapper.Offline);
                var newAccessToken = await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
                if (renewal == Renewal.Refused || string.IsNullOrWhiteSpace(newAccessToken))
                {
                    return Result<T>.Failure("SESSION_EXPIRED", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.");
                }

                using var retryRequest = BuildRequest(method, relativePath, body, newAccessToken);
                using var retryResponse = await _httpClient.SendAsync(retryRequest, until, ct).ConfigureAwait(false);
                return await read(retryResponse, ct).ConfigureAwait(false);
            }

            return await read(firstResponse, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result<T>.Failure("NETWORK_ERROR", UserMessageMapper.FromException(ex, UserMessageMapper.Offline));
        }
    }

    private async Task<string?> EnsureFreshAccessTokenAsync(CancellationToken ct)
    {
        var token = await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(token))
        {
            return null;
        }

        var expiresAt = await _tokenStorage.GetAccessTokenExpiresAtAsync().ConfigureAwait(false);
        if (expiresAt.HasValue && expiresAt.Value <= _clock.UtcNow.AddSeconds(60))
        {
            return await RenewSessionAsync(token, ct).ConfigureAwait(false) == Renewal.Unreachable
                ? token
                : await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
        }

        return token;
    }

    private enum Renewal { Done, Refused, Unreachable }

    private readonly object _renewLock = new();
    private Task<Renewal>? _renewing;

    /// <summary>
    /// Mỗi mã làm mới chỉ dùng được một lần: gửi hai lần thì máy chủ coi là bị trộm và đăng xuất mọi máy.
    /// Vì vậy các yêu cầu chạy song song phải chờ chung một lượt, và người gọi bỏ cuộc cũng không hủy lượt đó.
    /// </summary>
    private Task<Renewal> RenewSessionAsync(string usedAccessToken, CancellationToken ct)
    {
        Task<Renewal> renewing;
        lock (_renewLock)
        {
            if (_renewing is null || _renewing.IsCompleted) _renewing = Task.Run(() => RenewOnceAsync(usedAccessToken), CancellationToken.None);
            renewing = _renewing;
        }

        return renewing.WaitAsync(ct);
    }

    private async Task<Renewal> RenewOnceAsync(string usedAccessToken)
    {
        // Lượt trước vừa làm mới xong, hoặc người học vừa đăng xuất: mã đang giữ đã khác mã người gọi dùng
        if (await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false) != usedAccessToken) return Renewal.Done;
        var refreshToken = await _tokenStorage.GetRefreshTokenAsync().ConfigureAwait(false);
        var result = string.IsNullOrWhiteSpace(refreshToken) ? null : await RefreshAsync(refreshToken, CancellationToken.None).ConfigureAwait(false);
        // Đăng xuất hoặc đổi tài khoản trong lúc chờ thì không ghi đè phiên mới
        if (await _tokenStorage.GetRefreshTokenAsync().ConfigureAwait(false) != refreshToken) return Renewal.Done;
        if (result is { IsSuccess: true, Value: not null })
        {
            await _tokenStorage.SaveSessionAsync(result.Value).ConfigureAwait(false);
            return Renewal.Done;
        }

        if (result is not null && result.ErrorCode is not ("HTTP_401" or "HTTP_400")) return Renewal.Unreachable;
        await _tokenStorage.ClearSessionAsync().ConfigureAwait(false);
        return Renewal.Refused;
    }

    private HttpRequestMessage BuildRequest(HttpMethod method, string relativePath, object? body, string? accessToken)
    {
        var uri = new Uri($"{GetBaseUrl()}{relativePath}");
        var request = new HttpRequestMessage(method, uri);

        if (!string.IsNullOrWhiteSpace(accessToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        }

        if (body is not null)
        {
            request.Content = JsonContent.Create(body, options: JsonOptions);
        }

        return request;
    }

    private string GetBaseUrl() => _tokenStorage.GetApiBaseUrl().TrimEnd('/');

    private static async Task<Result<T>> ParseResponseAsync<T>(HttpResponseMessage response, bool expectBody, CancellationToken ct)
    {
        if (response.IsSuccessStatusCode)
        {
            if (!expectBody || response.StatusCode == HttpStatusCode.NoContent)
            {
                return Result<T>.Success(default!);
            }

            var value = await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct).ConfigureAwait(false);
            return value is not null
                ? Result<T>.Success(value)
                : Result<T>.Failure("EMPTY_RESPONSE", UserMessageMapper.Trouble);
        }

        var errorMessage = await ExtractErrorMessageAsync(response, ct).ConfigureAwait(false);
        var code = $"HTTP_{(int)response.StatusCode}";
        return Result<T>.Failure(code, UserMessageMapper.For(code, errorMessage));
    }

    private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return string.Empty;
            }

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;

            if (root.TryGetProperty("errors", out var errorsElement) && errorsElement.ValueKind == JsonValueKind.Object)
            {
                var messages = new List<string>();
                foreach (var prop in errorsElement.EnumerateObject())
                {
                    if (prop.Value.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var item in prop.Value.EnumerateArray())
                        {
                            if (item.GetString() is { Length: > 0 } msg)
                            {
                                messages.Add(msg);
                            }
                        }
                    }
                }

                if (messages.Count > 0)
                {
                    // Quá dài thì UserMessageMapper thay bằng câu chung: thà nói đúng lý do đầu tiên
                    string all = string.Join("\n", messages);
                    return UserMessageMapper.IsReadable(all) ? all : messages[0];
                }
            }

            if (root.TryGetProperty("detail", out var detail) && !string.IsNullOrWhiteSpace(detail.GetString()))
            {
                return detail.GetString()!;
            }

            if (root.TryGetProperty("title", out var title) && !string.IsNullOrWhiteSpace(title.GetString()))
            {
                return title.GetString()!;
            }
        }
        catch
        {
            // Fallback khi phản hồi không phải JSON ProblemDetails
        }

        return string.Empty;
    }
}
