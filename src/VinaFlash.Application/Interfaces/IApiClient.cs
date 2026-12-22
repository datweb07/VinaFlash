using VinaFlash.Application.Common;
using VinaFlash.Application.DTOs;
using VinaFlash.Application.Economy;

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
}
