using EnglishFlash.Application.Common;
using EnglishFlash.Application.DTOs;

namespace EnglishFlash.Application.Interfaces;

public interface IApiClient
{
    Task<Result<AuthResponse>> RegisterAsync(RegisterRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> LoginAsync(LoginRequest request, CancellationToken ct = default);
    Task<Result<AuthResponse>> RefreshAsync(string refreshToken, CancellationToken ct = default);
    Task LogoutAsync(string refreshToken, CancellationToken ct = default);
    Task<Result<SyncPullResponse>> PullAsync(DateTime? sinceUtc, CancellationToken ct = default);
    Task<Result<SyncPushResponse>> PushAsync(SyncPushRequest request, CancellationToken ct = default);
}
