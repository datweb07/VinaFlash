using System.Text.Json;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;
using EnglishFlash.Mobile.Config;

namespace EnglishFlash.Mobile.Services;

/// <summary>
/// Lưu AccessToken & RefreshToken bằng SecureStorage (Keystore trên Android).
/// Có fallback an toàn sang Preferences khi chạy Windows unpackaged (WindowsPackageType=None)
/// không hỗ trợ WinRT SecureStorage.
/// </summary>
public sealed class MauiSecureTokenStorageService : ITokenStorageService
{
    private const string AccessTokenKey = "ef_access_token";
    private const string RefreshTokenKey = "ef_refresh_token";
    private const string AccessExpiresKey = "ef_access_expires_utc";
    private const string CachedUserKey = "ef_cached_user_json";
    private const string LastSyncKey = "ef_last_sync_utc";

    public async Task SaveSessionAsync(AuthResponse auth)
    {
        await SetSecretAsync(AccessTokenKey, auth.AccessToken).ConfigureAwait(false);
        await SetSecretAsync(RefreshTokenKey, auth.RefreshToken).ConfigureAwait(false);

        Preferences.Default.Set(AccessExpiresKey, auth.AccessTokenExpiresAt.ToUniversalTime().Ticks);
        Preferences.Default.Set(CachedUserKey, JsonSerializer.Serialize(auth.User));
    }

    public Task<string?> GetAccessTokenAsync() => GetSecretAsync(AccessTokenKey);

    public Task<string?> GetRefreshTokenAsync() => GetSecretAsync(RefreshTokenKey);

    public Task<DateTime?> GetAccessTokenExpiresAtAsync()
    {
        long ticks = Preferences.Default.Get(AccessExpiresKey, 0L);
        DateTime? result = ticks > 0 ? new DateTime(ticks, DateTimeKind.Utc) : null;
        return Task.FromResult(result);
    }

    public Task<UserProfileDto?> GetCachedUserAsync()
    {
        var json = Preferences.Default.Get<string?>(CachedUserKey, null);
        if (string.IsNullOrWhiteSpace(json))
        {
            return Task.FromResult<UserProfileDto?>(null);
        }

        try
        {
            return Task.FromResult(JsonSerializer.Deserialize<UserProfileDto>(json));
        }
        catch
        {
            return Task.FromResult<UserProfileDto?>(null);
        }
    }

    public Task ClearSessionAsync()
    {
        RemoveSecret(AccessTokenKey);
        RemoveSecret(RefreshTokenKey);
        Preferences.Default.Remove(AccessExpiresKey);
        Preferences.Default.Remove(CachedUserKey);
        Preferences.Default.Remove(LastSyncKey);
        return Task.CompletedTask;
    }

    public DateTime? GetLastSyncedAtUtc()
    {
        long ticks = Preferences.Default.Get(LastSyncKey, 0L);
        return ticks > 0 ? new DateTime(ticks, DateTimeKind.Utc) : null;
    }

    public void SetLastSyncedAtUtc(DateTime? utcTimestamp)
    {
        if (utcTimestamp.HasValue)
        {
            Preferences.Default.Set(LastSyncKey, utcTimestamp.Value.ToUniversalTime().Ticks);
        }
        else
        {
            Preferences.Default.Remove(LastSyncKey);
        }
    }

    public string GetApiBaseUrl() => ApiConfig.BaseUrl;

    public void SetApiBaseUrl(string baseUrl)
    {
        // URL Production được cố định qua ApiConfig.ProductionBaseUrl
    }

    private static async Task SetSecretAsync(string key, string value)
    {
        try
        {
            await SecureStorage.Default.SetAsync(key, value).ConfigureAwait(false);
        }
        catch
        {
            Preferences.Default.Set(key, value);
        }
    }

    private static async Task<string?> GetSecretAsync(string key)
    {
        try
        {
            var value = await SecureStorage.Default.GetAsync(key).ConfigureAwait(false);
            if (!string.IsNullOrWhiteSpace(value))
            {
                return value;
            }
        }
        catch
        {
            // Fallback sang Preferences khi chạy Windows unpackaged
        }

        return Preferences.Default.Get<string?>(key, null);
    }

    private static void RemoveSecret(string key)
    {
        try
        {
            SecureStorage.Default.Remove(key);
        }
        catch
        {
            // Bỏ qua nếu nền tảng không hỗ trợ
        }

        Preferences.Default.Remove(key);
    }
}
