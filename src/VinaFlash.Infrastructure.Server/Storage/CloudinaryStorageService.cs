using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace VinaFlash.Infrastructure.Server.Storage;

public sealed class CloudinaryOptions
{
    public const string SectionName = "Cloudinary";
    public string? CloudName { get; set; }
    public string? ApiKey { get; set; }
    public string? ApiSecret { get; set; }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(CloudName) && !string.IsNullOrWhiteSpace(ApiKey) && !string.IsNullOrWhiteSpace(ApiSecret);
}

public static class MediaProvider
{
    /// <summary>Media__Provider = R2 hoặc Cloudinary. Bỏ trống thì ưu tiên R2 nếu đã đủ khóa, sau đó tới Cloudinary.</summary>
    public static bool UsesCloudinary(IConfiguration configuration)
    {
        string? chosen = configuration["Media:Provider"]?.Trim();
        if (!string.IsNullOrEmpty(chosen)) return string.Equals(chosen, "Cloudinary", StringComparison.OrdinalIgnoreCase);
        return configuration.GetSection(R2StorageOptions.SectionName).Get<R2StorageOptions>()?.IsConfigured != true
            && configuration.GetSection(CloudinaryOptions.SectionName).Get<CloudinaryOptions>()?.IsConfigured == true;
    }
}

/// <summary>Lưu ảnh và âm thanh lên Cloudinary. Máy chủ ký và gửi, nên khóa bí mật không bao giờ tới trình duyệt.</summary>
public sealed class CloudinaryStorageService : IMediaStorageService
{
    private readonly HttpClient _http;
    private readonly CloudinaryOptions _options;

    public CloudinaryStorageService(HttpClient http, IOptions<CloudinaryOptions> options)
    {
        _http = http;
        _options = options.Value;
    }

    public bool IsCloudConfigured => _options.IsConfigured;
    public bool UploadsThroughServer => true;

    public PresignedUploadResult CreatePresignedPutUrl(Guid assetId, string storageKey, string contentType, string fallbackBaseUrl, DateTime utcNow, int expiresInSeconds = 600) =>
        new($"/api/admin/media/upload/{assetId}", "", "Cloudinary", utcNow.AddSeconds(expiresInSeconds));

    public async Task<string> UploadAsync(string storageKey, string contentType, Stream content, CancellationToken ct)
    {
        var signed = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["public_id"] = Path.ChangeExtension(storageKey, null),
            ["timestamp"] = DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()
        };

        using var form = new MultipartFormDataContent();
        foreach (var (name, value) in signed) form.Add(new StringContent(value), name);
        form.Add(new StringContent(_options.ApiKey!.Trim()), "api_key");
        form.Add(new StringContent(Sign(signed, _options.ApiSecret!.Trim())), "signature");
        var file = new StreamContent(content);
        file.Headers.ContentType = MediaTypeHeaderValue.Parse(contentType);
        form.Add(file, "file", Path.GetFileName(storageKey));

        // Cloudinary xếp âm thanh vào loại "video"
        string kind = contentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase) ? "image" : "video";
        using var response = await _http.PostAsync($"https://api.cloudinary.com/v1_1/{Uri.EscapeDataString(_options.CloudName!.Trim())}/{kind}/upload", form, ct);
        if (!response.IsSuccessStatusCode) throw new HttpRequestException($"Cloudinary từ chối tệp, mã {(int)response.StatusCode}.");

        using var body = await JsonDocument.ParseAsync(await response.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        string url = body.RootElement.GetProperty("secure_url").GetString()!;
        return kind == "image" ? Optimized(url) : url;
    }

    /// <summary>Các tham số xếp theo tên, nối bằng "&amp;", dán khóa bí mật vào cuối rồi băm SHA-1.</summary>
    public static string Sign(IEnumerable<KeyValuePair<string, string>> parameters, string secret)
    {
        string text = string.Join("&", parameters.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => $"{p.Key}={p.Value}")) + secret;
        return Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(text)));
    }

    /// <summary>Tự chọn định dạng, độ nén và không vượt quá 1200 điểm ảnh bề ngang.</summary>
    public static string Optimized(string url) => url.Replace("/image/upload/", "/image/upload/f_auto,q_auto,c_limit,w_1200/", StringComparison.Ordinal);
}
