using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;

namespace VinaFlash.Infrastructure.Server.Storage;

public sealed class R2StorageOptions
{
    public const string SectionName = "R2";
    public string? AccountId { get; set; }
    public string? AccessKeyId { get; set; }
    public string? SecretAccessKey { get; set; }
    public string? BucketName { get; set; }
    public string? PublicBaseUrl { get; set; }

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(AccountId) &&
        !string.IsNullOrWhiteSpace(AccessKeyId) &&
        !string.IsNullOrWhiteSpace(SecretAccessKey) &&
        !string.IsNullOrWhiteSpace(BucketName);
}

public sealed record PresignedUploadResult(
    string UploadUrl,
    string PublicUrl,
    string Provider,
    DateTime ExpiresAtUtc);

public interface IMediaStorageService
{
    bool IsCloudConfigured { get; }

    /// <summary>true khi tệp phải gửi qua máy chủ này để ký, thay vì trình duyệt đẩy thẳng lên kho.</summary>
    bool UploadsThroughServer => false;

    /// <summary>Đẩy tệp lên kho và trả địa chỉ công khai. Chỉ gọi khi <see cref="UploadsThroughServer"/>.</summary>
    Task<string> UploadAsync(string storageKey, string contentType, Stream content, CancellationToken ct) => throw new NotSupportedException();
    PresignedUploadResult CreatePresignedPutUrl(
        Guid assetId,
        string storageKey,
        string contentType,
        string fallbackBaseUrl,
        DateTime utcNow,
        int expiresInSeconds = 600);
}

/// <summary>
/// Tạo Presigned PUT URL chuẩn AWS Signature V4 tương thích Cloudflare R2 (không cần thêm SDK nặng).
/// Tự động fallback sang endpoint local-upload khi dev chưa cấu hình biến môi trường R2.
/// </summary>
public sealed class MediaStorageService : IMediaStorageService
{
    private readonly R2StorageOptions _options;

    public bool IsCloudConfigured => _options.IsConfigured;

    public MediaStorageService(IOptions<R2StorageOptions> options)
    {
        _options = options.Value;
    }

    public PresignedUploadResult CreatePresignedPutUrl(
        Guid assetId,
        string storageKey,
        string contentType,
        string fallbackBaseUrl,
        DateTime utcNow,
        int expiresInSeconds = 600)
    {
        var expiresAt = utcNow.AddSeconds(expiresInSeconds);

        if (!_options.IsConfigured)
        {
            var baseUrl = fallbackBaseUrl.TrimEnd('/');
            var uploadUrl = $"{baseUrl}/api/admin/media/local-upload/{assetId}";
            var publicUrl = $"{baseUrl}/api/admin/media/local-file/{assetId}";
            return new PresignedUploadResult(uploadUrl, publicUrl, "LocalDev", expiresAt);
        }

        var host = $"{_options.AccountId}.r2.cloudflarestorage.com";
        var encodedKey = string.Join("/", storageKey.Split('/').Select(Uri.EscapeDataString));
        var canonicalUri = $"/{_options.BucketName}/{encodedKey}";

        var amzDate = utcNow.ToString("yyyyMMdd'T'HHmmss'Z'");
        var dateStamp = utcNow.ToString("yyyyMMdd");
        const string region = "auto";
        const string service = "s3";
        var credentialScope = $"{dateStamp}/{region}/{service}/aws4_request";

        var queryParams = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["X-Amz-Algorithm"] = "AWS4-HMAC-SHA256",
            ["X-Amz-Credential"] = $"{_options.AccessKeyId}/{credentialScope}",
            ["X-Amz-Date"] = amzDate,
            ["X-Amz-Expires"] = expiresInSeconds.ToString(),
            ["X-Amz-SignedHeaders"] = "host"
        };

        var canonicalQuery = string.Join("&", queryParams.Select(kv =>
            $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));

        var canonicalHeaders = $"host:{host}\n";
        var canonicalRequest = $"PUT\n{canonicalUri}\n{canonicalQuery}\n{canonicalHeaders}\nhost\nUNSIGNED-PAYLOAD";

        var stringToSign = $"AWS4-HMAC-SHA256\n{amzDate}\n{credentialScope}\n{Sha256Hex(canonicalRequest)}";
        var signingKey = GetSignatureKey(_options.SecretAccessKey!, dateStamp, region, service);
        var signature = HmacSha256Hex(signingKey, stringToSign);

        var presignedUrl = $"https://{host}{canonicalUri}?{canonicalQuery}&X-Amz-Signature={signature}";
        var publicBase = string.IsNullOrWhiteSpace(_options.PublicBaseUrl)
            ? $"https://{host}/{_options.BucketName}"
            : _options.PublicBaseUrl.TrimEnd('/');

        return new PresignedUploadResult(
            presignedUrl,
            $"{publicBase}/{encodedKey}",
            "CloudflareR2",
            expiresAt);
    }

    private static string Sha256Hex(string data)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(data));
        return Convert.ToHexString(hash).ToLowerInvariant();
    }

    private static byte[] HmacSha256(byte[] key, string data)
    {
        using var hmac = new HMACSHA256(key);
        return hmac.ComputeHash(Encoding.UTF8.GetBytes(data));
    }

    private static string HmacSha256Hex(byte[] key, string data) =>
        Convert.ToHexString(HmacSha256(key, data)).ToLowerInvariant();

    private static byte[] GetSignatureKey(string secretKey, string dateStamp, string region, string service)
    {
        var kDate = HmacSha256(Encoding.UTF8.GetBytes("AWS4" + secretKey), dateStamp);
        var kRegion = HmacSha256(kDate, region);
        var kService = HmacSha256(kRegion, service);
        return HmacSha256(kService, "aws4_request");
    }
}
