using VinaFlash.Application.Avatar;
using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;
using VinaFlash.Application.Practice;
using VinaFlash.Application.Quests;

namespace VinaFlash.Application.Interfaces;

public interface IApiClient
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<Result<SyncPullResponse>> PullAsync(DateTime? sinceUtc, CancellationToken ct = default);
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
}
