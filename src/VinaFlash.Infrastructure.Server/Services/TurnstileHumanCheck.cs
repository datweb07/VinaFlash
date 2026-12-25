using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace VinaFlash.Infrastructure.Server.Services;

public interface IHumanCheck
{
    bool IsConfigured { get; }

    /// <summary>true khi Cloudflare xác nhận mã hợp lệ, hoặc khi tính năng đang tắt.</summary>
    Task<bool> PassesAsync(string? token, CancellationToken ct = default);
}

/// <summary>Kiểm mã Cloudflare Turnstile. Mã chỉ dùng được một lần và sống 5 phút.</summary>
public sealed class TurnstileHumanCheck : IHumanCheck
{
    public const string VerifyUrl = "https://challenges.cloudflare.com/turnstile/v0/siteverify";
    private readonly HttpClient _http;
    private readonly string? _secret;
    private readonly ILogger<TurnstileHumanCheck> _logger;

    public TurnstileHumanCheck(HttpClient http, IConfiguration configuration, ILogger<TurnstileHumanCheck> logger)
    {
        _http = http;
        _secret = configuration["Turnstile:SecretKey"]?.Trim();
        _logger = logger;
    }

    public bool IsConfigured => !string.IsNullOrEmpty(_secret);

    public async Task<bool> PassesAsync(string? token, CancellationToken ct = default)
    {
        if (!IsConfigured) return true;
        if (string.IsNullOrWhiteSpace(token) || token.Length > 2048) return false;
        try
        {
            using var response = await _http.PostAsJsonAsync(VerifyUrl, new { secret = _secret, response = token }, ct);
            var body = await response.Content.ReadFromJsonAsync<JsonElement>(ct);
            return body.TryGetProperty("success", out var ok) && ok.ValueKind == JsonValueKind.True;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException && !ct.IsCancellationRequested)
        {
            _logger.LogWarning("Không gọi được Turnstile: {Reason}", ex.GetType().Name);
            return false;
        }
    }
}
