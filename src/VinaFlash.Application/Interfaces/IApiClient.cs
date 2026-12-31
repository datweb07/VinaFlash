using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Avatar;
using VinaFlash.Application.Compliance;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Events;
using VinaFlash.Application.Feed;
using VinaFlash.Application.League;
using VinaFlash.Application.Notifications;
using VinaFlash.Application.Personalization;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Quests;
using VinaFlash.Application.RichContent;
using VinaFlash.Application.Social;

namespace VinaFlash.Application.Interfaces;

public interface IApiClient
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> SignInWithGoogleAsync(GoogleSignInRequest request, CancellationToken ct = default);
    Task<Result<AuthFeaturesDto>> GetAuthFeaturesAsync(CancellationToken ct = default);
    Task<Result<bool>> ForgotPasswordAsync(ForgotPasswordRequest request, CancellationToken ct = default);
    Task<Result<bool>> ResetPasswordAsync(ResetPasswordRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default);
    Task<Result<bool>> LogoutEverywhereAsync(CancellationToken ct = default);
    Task<Result<bool>> MarkNotificationsReadAsync(CancellationToken ct = default);
    Task<Result<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<Result<SyncPullResponse>> PullAsync(DateTime? sinceUtc, CancellationToken ct = default);
    /// <summary>Máy chủ trước 1.5.0 trả về HTTP_404: dữ liệu vẫn nằm trên máy, gửi sau.</summary>
    Task<Result<VinaFlash.Application.Learner.LearnerSyncResponse>> SyncLearnerAsync(VinaFlash.Application.Learner.LearnerSyncRequest request, CancellationToken ct = default);
    Task<Result<SyncPushResponse>> PushAsync(SyncPushRequest request, CancellationToken ct = default);

    // Learning Content, Progress & Gamification (Giai đoạn 5 & 6)
    Task<Result<IReadOnlyList<CourseSummaryDto>>> GetCoursesAsync(CancellationToken ct = default);
    Task<Result<CourseBundleDto?>> GetCourseBundleAsync(Guid courseId, string? ifNoneMatchETag = null, CancellationToken ct = default);
    Task<Result<LessonAttemptResultDto>> SubmitLessonAttemptAsync(SubmitLessonAttemptRequest request, CancellationToken ct = default);
    Task<Result<UserProgressSummaryDto>> GetProgressSummaryAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<AchievementProgressDto>>> GetAchievementsAsync(CancellationToken ct = default);
    Task<Result<WeeklyLeaderboardDto>> GetWeeklyLeaderboardAsync(CancellationToken ct = default);
    Task<Result<UserProgressSummaryDto>> UpdateLearningPreferencesAsync(UpdateLearningPreferencesRequest request, CancellationToken ct = default);
    Task<Result<PlacementResultDto>> SubmitPlacementAsync(SubmitPlacementRequest request, CancellationToken ct = default);
    Task<Result<bool>> ResetPlacementAsync(Guid courseId, CancellationToken ct = default);

    // Economy & Shop (Giai đoạn 2)
    Task<Result<WalletDto>> GetWalletAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<ShopItemDto>>> GetShopCatalogAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<InventoryItemDto>>> GetInventoryAsync(CancellationToken ct = default);
    Task<Result<PurchaseShopItemResponse>> PurchaseShopItemAsync(PurchaseShopItemRequest request, CancellationToken ct = default);

    // Practice Center & Mistake Notebook (Giai đoạn 4)
    Task<Result<PracticeOverviewDto>> GetPracticeOverviewAsync(CancellationToken ct = default);
    Task<Result<PracticeSessionDto>> BuildPracticeSessionAsync(PracticeSessionRequest request, CancellationToken ct = default);
    Task<Result<IReadOnlyList<MistakeItemDto>>> GetPracticeMistakesAsync(int limit = 50, CancellationToken ct = default);
    Task<Result<SubmitPracticeResultDto>> SubmitPracticeSessionAsync(SubmitPracticeResultRequest request, CancellationToken ct = default);

    // Character Avatar & Profile Customization (Giai đoạn 5)
    Task<Result<CharacterProfileDto>> GetMyCharacterProfileAsync(CancellationToken ct = default);
    Task<Result<CharacterProfileDto>> UpdateMyCharacterProfileAsync(UpdateProfileCustomizationRequest request, CancellationToken ct = default);
    Task<Result<AvatarWardrobeDto>> GetAvatarWardrobeAsync(CancellationToken ct = default);
    Task<Result<AvatarConfigDto>> UpdateMyAvatarAsync(UpdateAvatarRequest request, CancellationToken ct = default);

    // Achievements 2.0 & Quests (Giai đoạn 6)
    Task<Result<IReadOnlyList<Achievement2Dto>>> GetAchievementsV2Async(CancellationToken ct = default);
    Task<Result<ClaimRewardResponseDto>> ClaimAchievementRewardAsync(Guid achievementId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<QuestProgressDto>>> GetQuestsAsync(CancellationToken ct = default);
    Task<Result<ClaimRewardResponseDto>> ClaimQuestRewardAsync(Guid questId, CancellationToken ct = default);

    // Social: Friends, Follow, Privacy & Public Profiles (Giai đoạn 7)
    Task<Result<IReadOnlyList<FriendSummaryDto>>> GetFriendsAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<FriendRequestDto>>> GetPendingFriendRequestsAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<FriendSuggestionDto>>> GetFriendSuggestionsAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<UserSearchResultDto>>> SearchUsersAsync(string query, CancellationToken ct = default);
    Task<Result<FriendRequestDto>> SendFriendRequestAsync(Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> RespondFriendRequestAsync(Guid friendshipId, bool accept, CancellationToken ct = default);
    Task<Result<bool>> RemoveOrCancelFriendAsync(Guid targetUserId, CancellationToken ct = default);
    Task<Result<ToggleFollowResponseDto>> ToggleFollowAsync(Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> BlockUserAsync(Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> UnblockUserAsync(Guid targetUserId, CancellationToken ct = default);
    Task<Result<bool>> ReportUserAsync(CreateUserReportRequest request, CancellationToken ct = default);
    Task<Result<PrivacySettingsDto>> GetPrivacySettingsAsync(CancellationToken ct = default);
    Task<Result<PrivacySettingsDto>> UpdatePrivacySettingsAsync(PrivacySettingsDto settings, CancellationToken ct = default);
    Task<Result<PublicUserProfileDto>> GetPublicProfileByUsernameAsync(string username, CancellationToken ct = default);

    // System-Generated Feed (Giai đoạn 8)
    Task<Result<FeedPageDto>> GetFeedAsync(string? cursor = null, int pageSize = 20, CancellationToken ct = default);
    Task<Result<ToggleReactionResponse>> ToggleFeedReactionAsync(Guid eventId, VinaFlash.Domain.Enums.ReactionType reaction, CancellationToken ct = default);

    // Friend Gifts, Friend Streaks & Friends Quests (Giai đoạn 9)
    Task<Result<IReadOnlyList<GiftCatalogItemDto>>> GetGiftCatalogAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<GiftInboxItemDto>>> GetGiftInboxAsync(CancellationToken ct = default);
    Task<Result<GiftInboxItemDto>> SendGiftAsync(SendGiftRequest request, CancellationToken ct = default);
    Task<Result<OpenGiftResponseDto>> OpenGiftAsync(Guid giftId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<FriendStreakDto>>> GetFriendStreaksAsync(CancellationToken ct = default);
    Task<Result<NudgeFriendResponseDto>> NudgeFriendAsync(Guid friendUserId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<FriendsQuestDto>>> GetActiveFriendsQuestsAsync(CancellationToken ct = default);
    Task<Result<FriendsQuestDto>> StartWeeklyFriendsQuestAsync(Guid friendUserId, CancellationToken ct = default);
    Task<Result<ClaimFriendsQuestResponseDto>> ClaimFriendsQuestAsync(Guid questId, CancellationToken ct = default);

    // Seasonal Events (Giai đoạn 10)
    Task<Result<ActiveEventsOverviewDto>> GetActiveSeasonalEventsAsync(CancellationToken ct = default);
    Task<Result<SeasonalEventDetailDto>> GetSeasonalEventDetailAsync(Guid eventId, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimEventTaskAsync(Guid eventId, Guid taskId, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimEventTierAsync(Guid eventId, int tierOrder, CancellationToken ct = default);
    Task<Result<PurchaseEventShopItemResponseDto>> PurchaseEventShopItemAsync(Guid eventId, PurchaseEventShopItemRequest request, CancellationToken ct = default);
    Task<Result<ClaimEventRewardResponseDto>> ClaimEventDailyGiftAsync(Guid eventId, int step, CancellationToken ct = default);

    // League 2.0 & Scoped Leaderboards (Giai đoạn 11)
    Task<Result<LeagueOverviewDto>> GetMyLeagueOverviewAsync(CancellationToken ct = default);
    Task<Result<ClaimLeagueRewardResponseDto>> ClaimLeagueRewardAsync(Guid leagueMemberId, CancellationToken ct = default);
    Task<Result<ScopedLeaderboardDto>> GetScopedLeaderboardAsync(VinaFlash.Domain.Enums.LeaderboardScope scope, int limit = 50, CancellationToken ct = default);

    // Personalization & Adaptive Placement 2.0 (Giai đoạn 12)
    Task<Result<PersonalizedDashboardDto>> GetPersonalizationDashboardAsync(CancellationToken ct = default);
    Task<Result<UserLearningGoalDto>> UpdateLearningGoalAsync(UpdateLearningGoalRequest request, CancellationToken ct = default);
    Task<Result<IReadOnlyList<AdaptivePlacementQuestionDto>>> GetAdaptivePlacementBankAsync(CancellationToken ct = default);
    Task<Result<AdaptivePlacementResultDto>> SubmitAdaptivePlacementAsync(SubmitAdaptivePlacementRequest request, CancellationToken ct = default);

    // Rich Content Library (Giai đoạn 13)
    Task<Result<IReadOnlyList<StoryReadingSummaryDto>>> GetStoriesAsync(VinaFlash.Domain.Enums.CefrLevel? level = null, CancellationToken ct = default);
    Task<Result<StoryReadingDetailDto>> GetStoryDetailAsync(Guid storyId, CancellationToken ct = default);
    Task<Result<DictionaryLookupDto>> LookupDictionaryWordAsync(string word, CancellationToken ct = default);
    Task<Result<DailySpotlightDto>> GetDailySpotlightAsync(CancellationToken ct = default);
    Task<Result<IReadOnlyList<OfflineContentPackDto>>> GetOfflineContentPacksAsync(CancellationToken ct = default);
    Task<Result<OfflineContentPackPayloadDto>> DownloadOfflineContentPackAsync(string packId, CancellationToken ct = default);

    // Notifications & Preferences (Giai đoạn 14)
    Task<Result<NotificationPreferenceDto>> GetNotificationPreferencesAsync(CancellationToken ct = default);
    Task<Result<NotificationPreferenceDto>> UpdateNotificationPreferencesAsync(NotificationPreferenceDto request, CancellationToken ct = default);
    Task<Result<bool>> RegisterDeviceTokenAsync(RegisterDeviceTokenRequest request, CancellationToken ct = default);
    Task<Result<IReadOnlyList<NotificationHistoryItemDto>>> GetNotificationHistoryAsync(int limit = 30, CancellationToken ct = default);

    // AI Tutor (Giai đoạn 15 - feature flag mặc định TẮT)
    Task<Result<AiTutorQuotaDto>> GetAiTutorStatusAsync(CancellationToken ct = default);

    /// <summary>Đánh thức máy chủ đang ngủ. Không cần đăng nhập, không báo lỗi.</summary>
    Task PingAsync(CancellationToken ct = default);
    // Năng lượng và gói
    Task<Result<Energy.EnergyDto>> GetEnergyAsync(CancellationToken ct = default);
    Task<Result<Energy.StartLessonResult>> StartEnergyLessonAsync(Energy.StartLessonRequest request, CancellationToken ct = default);
    Task<Result<Energy.EnergyDto>> RefundEnergyLessonAsync(Energy.RefundLessonRequest request, CancellationToken ct = default);
    Task<Result<Energy.EnergyDto>> BuyEnergyAsync(Energy.BuyEnergyRequest request, CancellationToken ct = default);
    Task<Result<Energy.EnergyDto>> SyncEnergyAsync(Energy.SyncEnergyRequest request, CancellationToken ct = default);
    Task<Result<Plans.PlanCatalogDto>> GetPlansAsync(CancellationToken ct = default);
    Task<Result<Plans.Entitlements>> GetMyPlanAsync(CancellationToken ct = default);
    Task<Result<Plans.PlanQuoteDto>> GetPlanQuoteAsync(Guid productId, CancellationToken ct = default);
    Task<Result<Plans.Entitlements>> StartPlanTrialAsync(CancellationToken ct = default);
    Task<Result<Plans.StreakRepairDto>> GetStreakRepairAsync(CancellationToken ct = default);
    Task<Result<Plans.StreakRepairDto>> RepairStreakAsync(CancellationToken ct = default);

    Task<Result<Payments.TopUpCatalogDto>> GetTopUpCatalogAsync(CancellationToken ct = default);
    Task<Result<Payments.PaymentOrderDto>> CreatePaymentOrderAsync(Payments.CreatePaymentOrderRequest request, CancellationToken ct = default);
    Task<Result<Payments.PaymentOrderDto>> GetPaymentOrderAsync(Guid orderId, CancellationToken ct = default);
    Task<Result<Payments.PaymentOrderDto>> CheckPaymentOrderAsync(Guid orderId, CancellationToken ct = default);
    Task<Result<Payments.PaymentOrderDto>> CancelPaymentOrderAsync(Guid orderId, CancellationToken ct = default);
    Task<Result<IReadOnlyList<Payments.PaymentOrderDto>>> GetPaymentHistoryAsync(CancellationToken ct = default);

    Task<Result<UnitChestDto>> OpenUnitChestAsync(Guid unitId, CancellationToken ct = default);
    Task<Result<HomeDto>> GetHomeAsync(CancellationToken ct = default);
    Task<Result<StreakCalendarDto>> GetStreakCalendarAsync(int year, int month, CancellationToken ct = default);
    Task<Result<IReadOnlyList<AiTutorScenarioDto>>> GetAiTutorScenariosAsync(CancellationToken ct = default);
    Task<Result<AiTutorSessionDto>> StartAiTutorSessionAsync(StartAiTutorSessionRequest request, CancellationToken ct = default);
    /// <summary>
    /// Gửi một câu và nhận trả lời từng phần. Máy chủ cũ chưa có đường này thì tự dùng cách cũ, <paramref name="heard"/> vẫn được gọi đúng thứ tự.
    /// Đứt giữa chừng thì trả lỗi; những mẩu đã báo vẫn dùng được, gửi lại cùng mã thì không bị trừ thêm lượt.
    /// </summary>
    Task<Result<AiTutorTurnResponse>> StreamAiTutorMessageAsync(Guid sessionId, SendAiTutorMessageRequest request, Action<AiTutorStreamEvent> heard, CancellationToken ct = default);
    Task<Result<AiMemoryDto>> GetAiMemoryAsync(CancellationToken ct = default);
    Task<Result<AiMemoryDto>> SetAiMemoryAsync(bool isOn, CancellationToken ct = default);
    /// <param name="id">Để trống là xóa hết.</param>
    Task<Result<bool>> ForgetAiMemoryAsync(Guid? id, CancellationToken ct = default);
    Task<Result<AiTutorTurnResponse>> SendAiTutorMessageAsync(Guid sessionId, SendAiTutorMessageRequest request, CancellationToken ct = default);
    Task<Result<AiExplanationDto>> ExplainExerciseAsync(AiExplainRequest request, CancellationToken ct = default);
    /// <summary>Báo một câu AI viết là không ổn. Máy chủ cũ chưa có đường này thì mã lỗi không phải mã của báo cáo.</summary>
    Task<Result<AiReportReceiptDto>> ReportAiAsync(CreateAiReportRequest request, CancellationToken ct = default);
    Task<Result<AiTutorPracticeDrillDto>> GenerateAiTutorPracticeDrillAsync(Guid sessionId, CancellationToken ct = default);

    // Privacy & Compliance (Giai đoạn 17)
    Task<Result<PrivacyPolicyDocumentDto>> GetPrivacyPolicyAsync(CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> GetPrivacyStatusAsync(CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> UpdatePrivacyConsentsAsync(UpdateConsentsRequest request, CancellationToken ct = default);
    Task<Result<UserDataExportDto>> ExportMyPersonalDataAsync(CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> RequestAccountDeletionAsync(RequestAccountDeletionRequest request, CancellationToken ct = default);
    Task<Result<PrivacyComplianceStatusDto>> CancelAccountDeletionAsync(CancellationToken ct = default);
}
