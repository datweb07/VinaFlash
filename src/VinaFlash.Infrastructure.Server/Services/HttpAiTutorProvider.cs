using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaFlash.Application.AiTutor;
using VinaFlash.Application.Interfaces;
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

    /// <summary>Chỉ dùng cho OpenAICompatible. Gemini đọc <see cref="Models"/>.</summary>
    public string Model { get; set => field = string.IsNullOrWhiteSpace(value) ? field : value.Trim(); } = "gemini-3.6-flash";

    /// <summary>
    /// Các mô hình Gemini theo thứ tự ưu tiên, mỗi mục "tên:mức nghĩ:lượt mỗi phút:lượt mỗi ngày".
    /// Hạn mức là số của gói miễn phí, tính cho cả dự án chứ không phải mỗi người.
    /// </summary>
    public string Models { get; set => field = string.IsNullOrWhiteSpace(value) ? field : value.Trim(); } =
        "gemini-helium:minimal:5:20,gemini-3.5-flash-lite:minimal:15:500,gemini-3.1-flash-lite:minimal:15:500";

    public string? BaseUrl { get; set; }
    public string ApiRevision { get; set; } = "2026-05-20";

    /// <summary>Chưa có chữ đầu tiên sau chừng này giây thì chuyển mô hình.</summary>
    public double FirstTextSeconds { get; set => field = Math.Clamp(value, 0.2, 30); } = 4;

    /// <summary>Im lặng tối đa giữa hai mẩu chữ, và thời gian chờ khi không còn mô hình nào để lùi.</summary>
    public int TimeoutSeconds { get; set => field = Math.Clamp(value, 1, 60); } = 20;

    /// <summary>Gồm cả phần mô hình tự nghĩ, để câu trả lời không bị cụt.</summary>
    public int MaxOutputTokens { get; set => field = Math.Clamp(value, 200, 8000); } = 1500;

    /// <summary>Tuổi tối thiểu để dùng AI. Điều khoản Gemini API yêu cầu 18.</summary>
    public int MinimumAge { get; set => field = Math.Clamp(value, 16, 21); } = 18;

    /// <summary>USD cho một triệu token. Gói miễn phí để 0, trần chi phí trong ngày không tính gì.</summary>
    public decimal PriceInPerMillion { get; set; }
    public decimal PriceOutPerMillion { get; set; }

    public bool IsFake => string.IsNullOrWhiteSpace(ApiKey) || string.Equals(Provider, "Fake", StringComparison.OrdinalIgnoreCase);
    public bool IsGemini => !IsFake && !string.Equals(Provider, "OpenAICompatible", StringComparison.OrdinalIgnoreCase);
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
    private readonly FakeAiTutorProvider _fakeFallback = new();
    private readonly IDateTimeProvider _clock;
    private readonly ILogger<HttpAiTutorProvider> _logger;
    private readonly GeminiStream _gemini;

    public HttpAiTutorProvider(HttpClient httpClient, IOptions<AiTutorOptions> options, AiModelBudget budget, IDateTimeProvider clock, ILogger<HttpAiTutorProvider> logger)
    {
        _httpClient = httpClient;
        _options = options.Value;
        _clock = clock;
        _logger = logger;
        _gemini = new GeminiStream(httpClient, _options, budget, logger);
    }

    public string ProviderName => _options.IsFake ? _fakeFallback.ProviderName : $"{_options.Provider}Http";

    /// <summary>Gom cả câu trả lời cho những chỗ không cần hiện dần, như Hỏi Flashy và app cũ.</summary>
    private sealed class WholeText : IAiTextSink
    {
        private readonly StringBuilder _text = new();
        private bool _ended;
        public bool HasShown => _ended && _text.ToString().Trim().Length > 0;
        public bool IsStopped => false;
        public string Text => _text.ToString().Trim();
        public Task TextAsync(string text)
        {
            _text.Append(text);
            return Task.CompletedTask;
        }
        public Task EndAsync()
        {
            _ended = true;
            return Task.CompletedTask;
        }
        public void Restart()
        {
            _ended = false;
            _text.Clear();
        }
    }

    public async Task<AiTutorProviderResponse> GenerateReplyAsync(AiTutorProviderRequest request, CancellationToken ct = default)
    {
        if (_options.IsFake) return await _fakeFallback.GenerateReplyAsync(request, ct);
        if (_options.IsGemini)
        {
            var whole = new WholeText();
            var reply = await StreamReplyAsync(request, whole, ct);
            return reply.IsSuccess ? reply with { ReplyEn = whole.Text } : reply;
        }

        return await GuardAsync(token => CallOpenAiCompatibleAsync(request, token), TimeSpan.FromSeconds(_options.TimeoutSeconds), ct);
    }

    public async Task<AiTutorProviderResponse> StreamReplyAsync(AiTutorProviderRequest request, IAiTextSink sink, CancellationToken ct = default)
    {
        if (_options.IsGemini) return await GuardAsync(token => _gemini.RunAsync(request, sink, _clock.UtcNow, token), TimeSpan.FromSeconds(90), ct);
        var reply = await GenerateReplyAsync(request, ct);
        if (!reply.IsSuccess) return reply;
        await sink.TextAsync(reply.ReplyEn);
        await sink.EndAsync();
        return reply;
    }

    public async Task WarmAsync(CancellationToken ct = default)
    {
        if (_options.IsGemini) await _gemini.WarmAsync(ct);
    }

    private async Task<AiTutorProviderResponse> GuardAsync(Func<CancellationToken, Task<AiTutorProviderResponse>> call, TimeSpan limit, CancellationToken ct)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timer.CancelAfter(limit);
        try
        {
            var reply = await call(timer.Token);
            // Hết lượt miễn phí của ngày không phải là AI hỏng
            if (reply.ErrorCode != "AI_GLOBAL_BUDGET_CAP") AiHealth.Record(reply.IsSuccess);
            return reply;
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            AiHealth.Record(false);
            _logger.LogWarning("AI Tutor HTTP request timed out for provider {Provider}.", ProviderName);
            return new AiTutorProviderResponse(false, string.Empty, null, 0, 0, ProviderName, "AI_TIMEOUT", "AI trả lời quá chậm. Bạn thử lại sau giây lát nhé, lượt này chưa bị trừ.");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            AiHealth.Record(false);
            // Tuyệt đối không log ApiKey hoặc nội dung nhạy cảm
            _logger.LogWarning(ex, "AI Tutor HTTP call failed for provider {Provider}.", ProviderName);
            return new AiTutorProviderResponse(false, string.Empty, null, 0, 0, ProviderName, "AI_NETWORK_ERROR", "Chưa nối được tới AI. Bạn thử lại sau nhé, lượt này chưa bị trừ.");
        }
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
            max_tokens = _options.MaxOutputTokens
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
                "AI_PROVIDER_ERROR", Sorry(res.StatusCode));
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

    private string Sorry(System.Net.HttpStatusCode status)
    {
        _logger.LogWarning("AI provider {Provider} answered {Status}.", ProviderName, (int)status);
        return status == System.Net.HttpStatusCode.TooManyRequests
            ? "AI đang có quá nhiều người dùng. Bạn thử lại sau ít phút nhé, lượt này chưa bị trừ."
            : "AI đang nghỉ một lát. Bạn thử lại sau nhé, lượt này chưa bị trừ.";
    }
}
