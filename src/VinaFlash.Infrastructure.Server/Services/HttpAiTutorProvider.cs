using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaFlash.Application.AiTutor;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Services;

public sealed class AiTutorOptions
{
    public const string SectionName = "AiTutor";

    /// <summary>
    /// "Fake" (mặc định an toàn khi chưa gắn key), "Gemini", hoặc "OpenAICompatible".
    /// </summary>
    public string Provider { get; set; } = "Fake";

    /// <summary>
    /// Đọc từ User Secrets / biến môi trường (KHÔNG hard-code, KHÔNG ghi log).
    /// </summary>
    public string? ApiKey { get; set; }

    public string Model { get; set => field = string.IsNullOrWhiteSpace(value) ? field : value.Trim(); } = "gemini-3.6-flash";
    public string? BaseUrl { get; set; }
    public int TimeoutSeconds { get; set; } = 20;
}

/// <summary>
/// Nhà cung cấp AI dùng HttpClient thuần (0 package bên thứ 3), hỗ trợ Gemini REST và OpenAI-compatible REST.
/// Khi chưa cấu hình ApiKey hoặc Provider = Fake sẽ tự động dùng FakeAiTutorProvider.
/// </summary>
public sealed class HttpAiTutorProvider : IAiTutor
{
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient;
    private readonly AiTutorOptions _options;
    private readonly FakeAiTutorProvider _fakeFallback;
    private readonly ILogger<HttpAiTutorProvider> _logger;

    public HttpAiTutorProvider(
        HttpClient httpClient,
        IOptions<AiTutorOptions> options,
        ILogger<HttpAiTutorProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _fakeFallback = new FakeAiTutorProvider();
        _logger = logger;
    }

    public string ProviderName =>
        string.IsNullOrWhiteSpace(_options.ApiKey) ||
        string.Equals(_options.Provider, "Fake", StringComparison.OrdinalIgnoreCase)
            ? _fakeFallback.ProviderName
            : $"{_options.Provider}Http";

    public async Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(_options.ApiKey) ||
            string.Equals(_options.Provider, "Fake", StringComparison.OrdinalIgnoreCase))
        {
            return await _fakeFallback.GenerateReplyAsync(request, ct);
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(_options.TimeoutSeconds, 5, 60)));

        try
        {
            if (string.Equals(_options.Provider, "OpenAICompatible", StringComparison.OrdinalIgnoreCase))
            {
                return await CallOpenAiCompatibleAsync(request, timeoutCts.Token);
            }

            return await CallGeminiRestAsync(request, timeoutCts.Token);
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("AI Tutor HTTP request timed out for provider {Provider}.", ProviderName);
            return new AiTutorProviderResponse(
                false, string.Empty, null, 0, 0, ProviderName,
                "AI_TIMEOUT", "AI Gia sư phản hồi quá chậm. Vui lòng thử lại sau giây lát.");
        }
        catch (Exception ex)
        {
            // Tuyệt đối không log ApiKey hoặc nội dung nhạy cảm
            _logger.LogWarning(ex, "AI Tutor HTTP call failed for provider {Provider}.", ProviderName);
            return new AiTutorProviderResponse(
                false, string.Empty, null, 0, 0, ProviderName,
                "AI_NETWORK_ERROR", "Không thể kết nối tới dịch vụ AI lúc này. Vui lòng thử lại sau.");
        }
    }

    private async Task<AiTutorProviderResponse> CallGeminiRestAsync(AiTutorProviderRequest request, CancellationToken ct)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://generativelanguage.googleapis.com/v1beta"
            : _options.BaseUrl.TrimEnd('/');
        var endpoint = $"{baseUrl}/models/{Uri.EscapeDataString(_options.Model)}:generateContent";

        var contents = new List<object>();
        foreach (var turn in request.History.TakeLast(10))
        {
            contents.Add(new
            {
                role = turn.Role == AiTutorRole.Assistant ? "model" : "user",
                parts = new[] { new { text = turn.Content } }
            });
        }
        contents.Add(new
        {
            role = "user",
            parts = new[] { new { text = request.LatestUserMessage } }
        });

        var payload = new
        {
            systemInstruction = new { parts = new[] { new { text = request.SystemPrompt } } },
            contents,
            generationConfig = new { temperature = 0.6, maxOutputTokens = 260 }
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload, options: JsonOpts)
        };
        httpReq.Headers.Add("x-goog-api-key", _options.ApiKey);

        using var res = await _httpClient.SendAsync(httpReq, ct);
        if (!res.IsSuccessStatusCode)
        {
            return new AiTutorProviderResponse(
                false, string.Empty, null, 0, 0, ProviderName,
                $"AI_HTTP_{(int)res.StatusCode}", "Dịch vụ AI tạm thời không sẵn sàng.");
        }

        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        string replyText = doc.RootElement
            .GetProperty("candidates")[0]
            .GetProperty("content")
            .GetProperty("parts")[0]
            .GetProperty("text")
            .GetString() ?? string.Empty;

        int promptTokens = 120;
        int completionTokens = 60;
        if (doc.RootElement.TryGetProperty("usageMetadata", out var usage))
        {
            if (usage.TryGetProperty("promptTokenCount", out var pt)) promptTokens = pt.GetInt32();
            if (usage.TryGetProperty("candidatesTokenCount", out var ctCount)) completionTokens = ctCount.GetInt32();
        }

        return new AiTutorProviderResponse(true, replyText.Trim(), null, promptTokens, completionTokens, ProviderName);
    }

    private async Task<AiTutorProviderResponse> CallOpenAiCompatibleAsync(AiTutorProviderRequest request, CancellationToken ct)
    {
        var baseUrl = string.IsNullOrWhiteSpace(_options.BaseUrl)
            ? "https://api.openai.com/v1"
            : _options.BaseUrl.TrimEnd('/');
        var endpoint = $"{baseUrl}/chat/completions";

        var messages = new List<object>
        {
            new { role = "system", content = request.SystemPrompt }
        };
        foreach (var turn in request.History.TakeLast(10))
        {
            messages.Add(new
            {
                role = turn.Role == AiTutorRole.Assistant ? "assistant" : "user",
                content = turn.Content
            });
        }
        messages.Add(new { role = "user", content = request.LatestUserMessage });

        var payload = new
        {
            model = _options.Model,
            messages,
            temperature = 0.6,
            max_tokens = 260
        };

        using var httpReq = new HttpRequestMessage(HttpMethod.Post, endpoint)
        {
            Content = JsonContent.Create(payload, options: JsonOpts)
        };
        httpReq.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.ApiKey);

        using var res = await _httpClient.SendAsync(httpReq, ct);
        if (!res.IsSuccessStatusCode)
        {
            return new AiTutorProviderResponse(
                false, string.Empty, null, 0, 0, ProviderName,
                $"AI_HTTP_{(int)res.StatusCode}", "Dịch vụ AI tạm thời không sẵn sàng.");
        }

        using var doc = await JsonDocument.ParseAsync(await res.Content.ReadAsStreamAsync(ct), cancellationToken: ct);
        string replyText = doc.RootElement
            .GetProperty("choices")[0]
            .GetProperty("message")
            .GetProperty("content")
            .GetString() ?? string.Empty;

        int promptTokens = 120;
        int completionTokens = 60;
        if (doc.RootElement.TryGetProperty("usage", out var usage))
        {
            if (usage.TryGetProperty("prompt_tokens", out var pt)) promptTokens = pt.GetInt32();
            if (usage.TryGetProperty("completion_tokens", out var ctCount)) completionTokens = ctCount.GetInt32();
        }

        return new AiTutorProviderResponse(true, replyText.Trim(), null, promptTokens, completionTokens, ProviderName);
    }
}
