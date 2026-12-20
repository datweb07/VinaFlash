using EnglishFlash.Application.DTOs;

namespace EnglishFlash.Application.Interfaces;

/// <summary>
/// Lưu trữ token JWT & trạng thái đồng bộ an toàn trên thiết bị (SecureStorage ở Mobile).
/// </summary>
public interface ITokenStorageService
{
    Task SaveSessionAsync(AuthResponse auth);
    Task<string?> GetAccessTokenAsync();
    Task<string?> GetRefreshTokenAsync();
    Task<DateTime?> GetAccessTokenExpiresAtAsync();
    Task<UserProfileDto?> GetCachedUserAsync();
    Task ClearSessionAsync();

    DateTime? GetLastSyncedAtUtc();
    void SetLastSyncedAtUtc(DateTime? utcTimestamp);

    string GetApiBaseUrl();
    void SetApiBaseUrl(string baseUrl);
}
