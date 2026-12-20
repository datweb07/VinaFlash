using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using EnglishFlash.Application.Common;
using EnglishFlash.Application.DTOs;
using EnglishFlash.Application.Interfaces;

namespace EnglishFlash.Infrastructure.Local.Services;

/// <summary>
/// HTTP Client giao tiếp với EnglishFlash.Api:
/// - Tự gắn JWT Bearer token
/// - Tự động xoay vòng (refresh) token khi sắp hết hạn hoặc gặp 401 và thử lại request 1 lần
/// - Đọc thông báo lỗi từ ProblemDetails / ValidationProblemDetails
/// </summary>
public sealed class EnglishFlashApiClient : IApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _httpClient;
    private readonly ITokenStorageService _tokenStorage;
    private readonly IDateTimeProvider _clock;

    public EnglishFlashApiClient(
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
            return Result<T>.Failure("NETWORK_ERROR", $"Không kết nối được tới máy chủ ({GetBaseUrl()}): {ex.Message}");
        }
    }

    private async Task<Result<T>> SendAuthorizedAsync<T>(
        HttpMethod method,
        string relativePath,
        object? body,
        bool expectBody,
        CancellationToken ct)
    {
        try
        {
            var accessToken = await EnsureFreshAccessTokenAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(accessToken))
            {
                return Result<T>.Failure("NOT_AUTHENTICATED", "Vui lòng đăng nhập trước khi đồng bộ.");
            }

            using var firstRequest = BuildRequest(method, relativePath, body, accessToken);
            using var firstResponse = await _httpClient.SendAsync(firstRequest, ct).ConfigureAwait(false);

            // Nếu gặp 401 -> thử refresh token 1 lần rồi gọi lại
            if (firstResponse.StatusCode == HttpStatusCode.Unauthorized)
            {
                var refreshed = await TryRefreshTokenAsync(ct).ConfigureAwait(false);
                if (!refreshed)
                {
                    await _tokenStorage.ClearSessionAsync().ConfigureAwait(false);
                    return Result<T>.Failure("SESSION_EXPIRED", "Phiên đăng nhập đã hết hạn, vui lòng đăng nhập lại.");
                }

                var newAccessToken = await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
                using var retryRequest = BuildRequest(method, relativePath, body, newAccessToken);
                using var retryResponse = await _httpClient.SendAsync(retryRequest, ct).ConfigureAwait(false);
                return await ParseResponseAsync<T>(retryResponse, expectBody, ct).ConfigureAwait(false);
            }

            return await ParseResponseAsync<T>(firstResponse, expectBody, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            return Result<T>.Failure("NETWORK_ERROR", $"Không kết nối được tới máy chủ ({GetBaseUrl()}): {ex.Message}");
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
            bool refreshed = await TryRefreshTokenAsync(ct).ConfigureAwait(false);
            if (refreshed)
            {
                return await _tokenStorage.GetAccessTokenAsync().ConfigureAwait(false);
            }
        }

        return token;
    }

    private async Task<bool> TryRefreshTokenAsync(CancellationToken ct)
    {
        var refreshToken = await _tokenStorage.GetRefreshTokenAsync().ConfigureAwait(false);
        if (string.IsNullOrWhiteSpace(refreshToken))
        {
            return false;
        }

        var result = await RefreshAsync(refreshToken, ct).ConfigureAwait(false);
        if (!result.IsSuccess || result.Value is null)
        {
            return false;
        }

        await _tokenStorage.SaveSessionAsync(result.Value).ConfigureAwait(false);
        return true;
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
                : Result<T>.Failure("EMPTY_RESPONSE", "Máy chủ trả về dữ liệu rỗng.");
        }

        var errorMessage = await ExtractErrorMessageAsync(response, ct).ConfigureAwait(false);
        return Result<T>.Failure($"HTTP_{(int)response.StatusCode}", errorMessage);
    }

    private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response, CancellationToken ct)
    {
        try
        {
            var raw = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if (string.IsNullOrWhiteSpace(raw))
            {
                return $"Lỗi HTTP {(int)response.StatusCode} ({response.ReasonPhrase}).";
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
                    return string.Join("\n", messages);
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

        return $"Yêu cầu thất bại (HTTP {(int)response.StatusCode}).";
    }
}
