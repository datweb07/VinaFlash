using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using VinaFlash.Application.AiTutor;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Services;

/// <summary>Gọi Gemini qua Interactions API, nhận chữ theo dòng, hỏng thì lùi sang mô hình kế tiếp.</summary>
public sealed class GeminiStream(HttpClient http, AiTutorOptions options, AiModelBudget budget, ILogger logger)
{
    private const string Root = "https://generativelanguage.googleapis.com/v1beta";
    private static readonly TimeSpan RestAfterFailure = TimeSpan.FromSeconds(120);
    private static readonly JsonSerializerOptions JsonOpts = new(JsonSerializerDefaults.Web);

    private string BaseUrl => string.IsNullOrWhiteSpace(options.BaseUrl) ? Root : options.BaseUrl.TrimEnd('/');

    /// <param name="Outcome">ok, slow, limit, error, empty, cut, left.</param>
    private sealed record Attempt(string Outcome, bool IsDone, AiTutorProviderResponse? Reply = null, DateTime? RestUntil = null, string? Why = null);

    public async Task<AiTutorProviderResponse> RunAsync(AiTutorProviderRequest request, IAiTextSink sink, DateTime now, CancellationToken ct)
    {
        var tried = new HashSet<string>();
        while (await budget.TakeAsync(tried, ct) is { } turn)
        {
            tried.Add(turn.Model.Name);
            var watch = Stopwatch.StartNew();
            int? first = null;
            var attempt = await TryAsync(request, turn, sink, now, () => first ??= (int)watch.ElapsedMilliseconds, ct);
            await budget.RecordAsync(turn.Model, attempt.Outcome, first, (int)watch.ElapsedMilliseconds, attempt.RestUntil);
            ct.ThrowIfCancellationRequested();
            if (attempt.IsDone) return attempt.Reply! with { FirstTextMs = first ?? 0, Tries = tried.Count };
            logger.LogWarning("AI model {Model}: {Outcome} ({Why}) after {Elapsed} ms.", turn.Model.Name, attempt.Outcome, attempt.Why, watch.ElapsedMilliseconds);
            sink.Restart();
        }

        if (await budget.IsSpentAsync(ct)) return Fail("AI_GLOBAL_BUDGET_CAP", "Hôm nay cả app đã dùng hết lượt trò chuyện miễn phí. Mai lại có lượt mới, bạn học bài khác nhé.", tried.Count);
        // Google đã gỡ hết mô hình hoặc khóa không còn dùng được: đừng bảo người học gửi lại mãi
        return await budget.IsGoneAsync(ct)
            ? Fail("AI_TUTOR_DISABLED", "Bông đang nghỉ. Bạn học bài khác nhé, lượt này chưa bị trừ.", tried.Count)
            : Fail("AI_PROVIDER_ERROR", "AI đang bận. Bạn thử lại sau ít phút nhé, lượt này chưa bị trừ.", tried.Count);
    }

    /// <summary>Mô hình không còn, hoặc khóa bị từ chối: gọi lại ngay cũng vậy.</summary>
    private static bool IsGone(HttpStatusCode status, string body) =>
        status is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
        || status == HttpStatusCode.BadRequest && body.Contains("API_KEY_INVALID", StringComparison.Ordinal);

    private static AiTutorProviderResponse Fail(string code, string message, int tries) =>
        new(false, string.Empty, null, 0, 0, "Gemini", code, message) { Tries = tries };

    private async Task<Attempt> TryAsync(AiTutorProviderRequest request, AiModelTurn turn, IAiTextSink sink, DateTime now, Action onFirst, CancellationToken ct)
    {
        using var timer = CancellationTokenSource.CreateLinkedTokenSource(ct);
        // Hết chỗ lùi thì chờ thêm còn hơn báo lỗi
        timer.CancelAfter(TimeSpan.FromSeconds(turn.IsLast ? options.TimeoutSeconds : options.FirstTextSeconds));
        bool any = false, completed = false;
        int input = 0, output = 0;
        AiTutorProviderResponse Reply(bool ok) => new(ok, string.Empty, null, input, output, turn.Model.Name,
            ok ? null : "AI_CUT", ok ? null : "Bông bị ngắt giữa câu. Bạn nói lại giúp nhé, lượt này chưa bị trừ.");

        try
        {
            using var message = new HttpRequestMessage(HttpMethod.Post, $"{BaseUrl}/interactions") { Content = JsonContent.Create(Payload(request, turn.Model), options: JsonOpts) };
            message.Headers.Add("x-goog-api-key", options.ApiKey);
            message.Headers.Add("Api-Revision", options.ApiRevision);
            using var response = await http.SendAsync(message, HttpCompletionOption.ResponseHeadersRead, timer.Token);
            if (!response.IsSuccessStatusCode)
            {
                string body = await response.Content.ReadAsStringAsync(timer.Token);
                return response.StatusCode == HttpStatusCode.TooManyRequests
                    ? new Attempt("limit", false, RestUntil: LimitEnds(body, now), Why: "429")
                    : new Attempt(IsGone(response.StatusCode, body) ? AiModelBudget.Gone : "error", false, RestUntil: now + RestAfterFailure, Why: ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture));
            }

            using var reader = new StreamReader(await response.Content.ReadAsStreamAsync(timer.Token));
            while (await reader.ReadLineAsync(timer.Token) is { } line)
            {
                if (!line.StartsWith("data:", StringComparison.Ordinal)) continue;
                string data = line[5..].Trim();
                if (data is "" or "[DONE]") continue;
                using var doc = JsonDocument.Parse(data);
                var root = doc.RootElement;
                switch (Text(root, "event_type"))
                {
                    case "step.delta" when root.TryGetProperty("delta", out var delta) && Text(delta, "type") == "text" && Text(delta, "text") is { Length: > 0 } text:
                        if (!any)
                        {
                            any = true;
                            onFirst();
                        }
                        timer.CancelAfter(TimeSpan.FromSeconds(options.TimeoutSeconds));
                        await sink.TextAsync(text);
                        if (sink.IsStopped) return new Attempt("ok", true, Reply(true));
                        break;
                    case "interaction.completed" when root.TryGetProperty("interaction", out var done):
                        completed = Text(done, "status") is null or "completed";
                        if (done.TryGetProperty("usage", out var usage))
                        {
                            input = Number(usage, "total_input_tokens");
                            output = Number(usage, "total_output_tokens") + Number(usage, "total_thought_tokens");
                        }
                        break;
                    case "error":
                        completed = false;
                        any = any && sink.HasShown;
                        goto Ended;
                }
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            return new Attempt("left", true, Reply(false));
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or IOException or JsonException)
        {
            bool slow = ex is OperationCanceledException;
            if (sink.HasShown) return new Attempt("cut", true, Reply(false), now + RestAfterFailure);
            return new Attempt(slow ? "slow" : "error", false, RestUntil: now + RestAfterFailure, Why: ex.GetType().Name);
        }

    Ended:
        if (completed)
        {
            await sink.EndAsync();
            // Chỉ có phần suy nghĩ hoặc phần kèm theo mà không có lời nói thì coi như hỏng
            return sink.HasShown || sink.IsStopped ? new Attempt("ok", true, Reply(true)) : new Attempt("empty", false);
        }
        return sink.HasShown ? new Attempt("cut", true, Reply(false)) : new Attempt(any ? "cut" : "empty", false);
    }

    private object Payload(AiTutorProviderRequest request, AiModel model) => new
    {
        model = model.Name,
        system_instruction = request.SystemPrompt,
        input = request.History.TakeLast(10).Select(t => Step(t.Role == AiTutorRole.Assistant ? "model_output" : "user_input", t.Content))
            .Append(Step("user_input", request.LatestUserMessage)).ToArray(),
        // Không gửi temperature, top_p, top_k: Helium bỏ qua hai cái đầu và báo lỗi với cái thứ ba
        generation_config = new { thinking_level = model.Thinking, max_output_tokens = options.MaxOutputTokens },
        store = false,
        stream = true
    };

    private static object Step(string type, string text) => new { type, content = new[] { new { type = "text", text } } };

    private static string? Text(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static int Number(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.TryGetInt32(out int n) ? n : 0;

    /// <summary>
    /// Google từ chối vì hết lượt: hết theo ngày thì nghỉ tới nửa đêm giờ Thái Bình Dương, theo phút thì nghỉ đúng số giây họ nói.
    /// Khuôn của lỗi không có trong tài liệu nên tìm theo chữ.
    /// </summary>
    public static DateTime LimitEnds(string body, DateTime now)
    {
        if (body.Contains("PerDay", StringComparison.OrdinalIgnoreCase) || body.Contains("per day", StringComparison.OrdinalIgnoreCase)) return AiModelBudget.NextDay(now);
        int at = body.IndexOf("retryDelay", StringComparison.OrdinalIgnoreCase);
        if (at < 0) at = body.IndexOf("retry in ", StringComparison.OrdinalIgnoreCase);
        if (at >= 0)
        {
            string digits = new([.. body[at..].SkipWhile(c => !char.IsDigit(c)).TakeWhile(c => char.IsDigit(c) || c == '.')]);
            if (double.TryParse(digits.TrimEnd('.'), NumberStyles.Float, CultureInfo.InvariantCulture, out double seconds) && seconds is > 0 and < 86400) return now.AddSeconds(Math.Ceiling(seconds) + 1);
        }
        return now.AddSeconds(60);
    }

    /// <summary>Hỏi thông tin mô hình đầu tiên, chỉ để mở sẵn đường truyền. Việc này không tính vào lượt.</summary>
    public async Task WarmAsync(CancellationToken ct)
    {
        using var message = new HttpRequestMessage(HttpMethod.Get, $"{BaseUrl}/models/{Uri.EscapeDataString(budget.Models[0].Name)}");
        message.Headers.Add("x-goog-api-key", options.ApiKey);
        using var response = await http.SendAsync(message, ct);
        await response.Content.CopyToAsync(Stream.Null, ct);
    }
}
