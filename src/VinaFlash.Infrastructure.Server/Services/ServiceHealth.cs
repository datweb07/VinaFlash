using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;
using VinaFlash.Application.Diagnostics;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Entities;
using VinaFlash.Infrastructure.Server.Payments;
using VinaFlash.Infrastructure.Server.Persistence;
using VinaFlash.Infrastructure.Server.Storage;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed record ServiceStatusDto(string Key, string Name, string Purpose, bool Configured, IReadOnlyList<string> Missing);
public sealed record ServiceTestDto(bool Ok, string Message);

public interface IServiceHealth
{
    IReadOnlyList<ServiceStatusDto> List();

    /// <summary>Gọi thử dịch vụ. Câu trả về không bao giờ chứa khóa hay nội dung phản hồi gốc. Trả null khi không có dịch vụ này.</summary>
    Task<ServiceTestDto?> TestAsync(string key, CancellationToken ct);
}

public sealed class ServiceHealth : IServiceHealth
{
    private readonly HttpClient _http;
    private readonly IConfiguration _configuration;
    private readonly AppDbContext _db;
    private readonly FcmAccessTokenProvider _fcm;
    private readonly ISepayClient _sepay;
    private readonly PaymentOptions _payment;
    private readonly AiTutorOptions _ai;
    private readonly MediaStorageService _r2;
    private readonly ErrorReporter _errors;

    public ServiceHealth(HttpClient http, IConfiguration configuration, AppDbContext db, FcmAccessTokenProvider fcm, ISepayClient sepay,
        IOptions<PaymentOptions> payment, IOptions<AiTutorOptions> ai, MediaStorageService r2, ErrorReporter errors)
    {
        (_http, _configuration, _db, _fcm, _sepay) = (http, configuration, db, fcm, sepay);
        (_payment, _ai, _r2, _errors) = (payment.Value, ai.Value, r2, errors);
    }

    public IReadOnlyList<ServiceStatusDto> List() =>
    [
        new("database", "Cơ sở dữ liệu", "Lưu mọi dữ liệu", true, []),
        .. ServiceCatalog.Optional.Select(s =>
        {
            var missing = ServiceCatalog.Missing(s, _configuration);
            return new ServiceStatusDto(s.Key, s.Name, s.Purpose, missing.Count == 0, missing);
        })
    ];

    public async Task<ServiceTestDto?> TestAsync(string key, CancellationToken ct)
    {
        var status = List().FirstOrDefault(s => s.Key == key);
        if (status is null) return null;
        if (!status.Configured) return new(false, "Chưa đặt đủ biến: " + string.Join(", ", status.Missing));

        try
        {
            return key switch
            {
                "database" => await _db.Database.CanConnectAsync(ct) ? new(true, "Kết nối được.") : new(false, "Không kết nối được."),
                "email" => await ProbeAsync(new(HttpMethod.Get, "https://api.brevo.com/v3/account") { Headers = { { "api-key", Value("Email:BrevoApiKey") } } }, ct),
                "google" => await ProbeGoogleAsync(ct),
                "fcm" => await _fcm.GetAsync(ct) is not null ? new(true, "Google chấp nhận tài khoản dịch vụ.") : new(false, "Không đọc được tài khoản dịch vụ."),
                "jobs" => await LastJobAsync(ct),
                "payment" => _payment.Problems() is { Count: > 0 } problems ? new(false, string.Join("; ", problems)) : new(true, "Cấu hình hợp lệ. Hãy thử thêm bằng gói 2.000 đ."),
                "sepay" => new(true, $"Đọc được giao dịch, {(await _sepay.GetIncomingAsync(DateTime.UtcNow.AddHours(-1), null, ct)).Count} khoản vào trong 1 giờ qua."),
                "r2" => await ProbeR2Async(ct),
                "cloudinary" => await ProbeAsync(Basic($"https://api.cloudinary.com/v1_1/{Uri.EscapeDataString(Value("Cloudinary:CloudName"))}/ping", Value("Cloudinary:ApiKey"), Value("Cloudinary:ApiSecret")), ct),
                "turnstile" => await ProbeTurnstileAsync(ct),
                "sentry" => !_errors.IsConfigured ? new(false, "DSN không đúng dạng.")
                    : await _errors.SendAsync(_errors.Describe(new InvalidOperationException("Thử từ trang quản trị"), "admin-test"), ct)
                        ? new(true, "Đã gửi một lỗi thử, xem ở trang Issues của Sentry.") : new(false, "Sentry không nhận."),
                "ai" => await ProbeAiAsync(ct),
                "web" => await ProbeAsync(new(HttpMethod.Get, $"{Value("Web:PublicUrl").TrimEnd('/')}/privacy"), ct),
                _ => null
            };
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new(false, "Quá thời gian chờ.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new(false, ex is HttpRequestException { StatusCode: { } code } ? $"Bị từ chối, mã {(int)code}." : "Không gọi được, kiểm tra lại giá trị đã điền.");
        }
    }

    private string Value(string key) => _configuration[key]?.Trim() ?? "";

    private static HttpRequestMessage Basic(string url, string user, string password) => new(HttpMethod.Get, url)
    {
        Headers = { Authorization = new AuthenticationHeaderValue("Basic", Convert.ToBase64String(Encoding.UTF8.GetBytes($"{user}:{password}"))) }
    };

    private async Task<ServiceTestDto> ProbeAsync(HttpRequestMessage request, CancellationToken ct)
    {
        using (request)
        using (var response = await _http.SendAsync(request, ct))
        {
            return response.IsSuccessStatusCode ? new(true, "Đang chạy tốt.") : new(false, $"Bị từ chối, mã {(int)response.StatusCode}.");
        }
    }

    private async Task<ServiceTestDto> ProbeR2Async(CancellationToken ct)
    {
        var target = _r2.CreatePresignedPutUrl(Guid.Empty, "health/check.txt", "text/plain", "", DateTime.UtcNow);
        var uploaded = await ProbeAsync(new(HttpMethod.Put, target.UploadUrl) { Content = new StringContent("ok") }, ct);
        if (!uploaded.Ok) return uploaded;
        var read = await ProbeAsync(new(HttpMethod.Get, target.PublicUrl), ct);
        return read.Ok ? new(true, "Ghi và đọc công khai đều được.") : new(false, "Ghi được nhưng không đọc công khai được, kiểm tra R2__PublicBaseUrl.");
    }

    private async Task<ServiceTestDto> ProbeTurnstileAsync(CancellationToken ct)
    {
        using var response = await _http.PostAsJsonAsync(TurnstileHumanCheck.VerifyUrl, new { secret = Value("Turnstile:SecretKey"), response = "x" }, ct);
        string body = await response.Content.ReadAsStringAsync(ct);
        return body.Contains("invalid-input-secret", StringComparison.Ordinal) ? new(false, "Khóa bí mật sai.") : new(true, "Khóa bí mật đúng.");
    }

    /// <summary>Đổi thử một mã bịa: Google báo sai khóa trước, khóa đúng thì mới chê mã.</summary>
    private async Task<ServiceTestDto> ProbeGoogleAsync(CancellationToken ct)
    {
        using var form = new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["code"] = "x", ["client_id"] = Value("Google:ClientId"), ["client_secret"] = Value("Google:ClientSecret"),
            ["redirect_uri"] = "http://localhost", ["grant_type"] = "authorization_code"
        });
        using var response = await _http.PostAsync(new Identity.GoogleSignInOptions().TokenUrl, form, ct);
        string body = await response.Content.ReadAsStringAsync(ct);
        return body.Contains("invalid_client", StringComparison.Ordinal) ? new(false, "Google__ClientId hoặc Google__ClientSecret sai.")
            : body.Contains("invalid_grant", StringComparison.Ordinal) || body.Contains("redirect_uri_mismatch", StringComparison.Ordinal) ? new(true, "Google nhận khóa. Hãy đăng nhập thử trong app.")
            : new(false, $"Google trả lời lạ, mã {(int)response.StatusCode}.");
    }

    private Task<ServiceTestDto> ProbeAiAsync(CancellationToken ct)
    {
        if (!string.Equals(_ai.Provider, "Gemini", StringComparison.OrdinalIgnoreCase)) return Task.FromResult(new ServiceTestDto(true, "Đã cấu hình. Hãy hỏi thử trong app."));
        string root = string.IsNullOrWhiteSpace(_ai.BaseUrl) ? "https://generativelanguage.googleapis.com/v1beta" : _ai.BaseUrl.TrimEnd('/');
        return ProbeAsync(new(HttpMethod.Get, $"{root}/models/{Uri.EscapeDataString(AiModel.Parse(_ai.Models)[0].Name)}") { Headers = { { "x-goog-api-key", _ai.ApiKey!.Trim() } } }, ct);
    }

    private async Task<ServiceTestDto> LastJobAsync(CancellationToken ct)
    {
        var last = await _db.Set<JobRun>().AsNoTracking().OrderByDescending(j => j.StartedAtUtc).Select(j => (DateTime?)j.StartedAtUtc).FirstOrDefaultAsync(ct);
        return last is null ? new(false, "Chưa chạy lần nào. Kiểm tra JOBS_SECRET trên GitHub.")
            : DateTime.UtcNow - last > TimeSpan.FromHours(26) ? new(false, "Hơn một ngày chưa chạy. Xem tab Actions trên GitHub.")
            : new(true, $"Lần gần nhất: {PaymentRules.ToVietnamTime(last.Value):HH:mm dd/MM}.");
    }

}
