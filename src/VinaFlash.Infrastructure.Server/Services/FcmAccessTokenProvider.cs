using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed record FcmAccess(string ProjectId, string Token, DateTime ExpiresAtUtc);

/// <summary>
/// Đổi tài khoản dịch vụ Firebase lấy mã truy cập (JWT RS256), giữ tới gần hết hạn.
/// Fcm:ServiceAccountJson nhận nguyên nội dung file JSON hoặc bản mã hóa base64 của nó.
/// </summary>
public sealed class FcmAccessTokenProvider
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly IConfiguration _configuration;
    private readonly SemaphoreSlim _lock = new(1, 1);
    private FcmAccess? _cached;

    public FcmAccessTokenProvider(IConfiguration configuration) => _configuration = configuration;

    public async Task<FcmAccess?> GetAsync(CancellationToken ct)
    {
        if (_cached is { } fresh && fresh.ExpiresAtUtc > DateTime.UtcNow) return fresh;

        await _lock.WaitAsync(ct);
        try
        {
            if (_cached is { } again && again.ExpiresAtUtc > DateTime.UtcNow) return again;

            var raw = _configuration["Fcm:ServiceAccountJson"]?.Trim();
            if (string.IsNullOrEmpty(raw)) return null;
            if (!raw.StartsWith('{')) raw = Encoding.UTF8.GetString(Convert.FromBase64String(raw));

            using var account = JsonDocument.Parse(raw);
            var root = account.RootElement;
            string tokenUri = root.GetProperty("token_uri").GetString()!;
            var issued = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            string unsigned = Encode(JsonSerializer.SerializeToUtf8Bytes(new { alg = "RS256", typ = "JWT" })) + "." +
                Encode(JsonSerializer.SerializeToUtf8Bytes(new
                {
                    iss = root.GetProperty("client_email").GetString(),
                    scope = "https://www.googleapis.com/auth/firebase.messaging",
                    aud = tokenUri,
                    iat = issued,
                    exp = issued + 3600
                }));

            using var rsa = RSA.Create();
            rsa.ImportFromPem(root.GetProperty("private_key").GetString());
            var signature = rsa.SignData(Encoding.ASCII.GetBytes(unsigned), HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);

            using var response = await Http.PostAsync(tokenUri, new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["grant_type"] = "urn:ietf:params:oauth:grant-type:jwt-bearer",
                ["assertion"] = unsigned + "." + Encode(signature)
            }), ct);
            response.EnsureSuccessStatusCode();
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);

            return _cached = new FcmAccess(
                root.GetProperty("project_id").GetString()!,
                body.GetProperty("access_token").GetString()!,
                DateTime.UtcNow.AddSeconds(body.GetProperty("expires_in").GetInt32() - 300));
        }
        finally
        {
            _lock.Release();
        }
    }

    private static string Encode(byte[] data) => Convert.ToBase64String(data).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
