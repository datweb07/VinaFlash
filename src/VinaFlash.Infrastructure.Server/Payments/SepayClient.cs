using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using VinaFlash.Application.Payments;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Infrastructure.Server.Payments;

/// <summary>Một khoản tiền vào, đã quy về cùng một dạng dù từ webhook hay từ API giao dịch.</summary>
public sealed record IncomingTransfer(
    string SepayId,
    PaymentEventSource Source,
    string Gateway,
    DateTime TransferredAtUtc,
    long AmountVnd,
    string? Code,
    string Content,
    string ReferenceCode)
{
    public string Fingerprint => PaymentRules.Fingerprint(ReferenceCode, AmountVnd, TransferredAtUtc, Content);
}

public enum WebhookReading { Accepted, Ignored, Malformed }

public static class SepayPayload
{
    /// <summary>Chỉ nhận tiền vào đúng tài khoản của mình. Cố ý không đọc trường accumulated (số dư).</summary>
    public static (WebhookReading Reading, IncomingTransfer? Transfer) ReadWebhook(byte[] body, string accountNumber)
    {
        try
        {
            using var json = JsonDocument.Parse(body);
            var root = json.RootElement;
            string id = Text(root, "id");
            if (id.Length == 0 || Text(root, "transferType") is not { Length: > 0 } type) return (WebhookReading.Malformed, null);
            if (type != "in") return (WebhookReading.Ignored, null);
            if (!IsMine(accountNumber, Text(root, "accountNumber"), Text(root, "subAccount"))) return (WebhookReading.Ignored, null);
            if (!TryAmount(root, "transferAmount", out long amount) || !TryTime(Text(root, "transactionDate"), out var time)) return (WebhookReading.Malformed, null);

            return (WebhookReading.Accepted, new IncomingTransfer(
                $"wh:{id}", PaymentEventSource.Webhook, Text(root, "gateway"), time, amount,
                Text(root, "code"), $"{Text(root, "content")}", Text(root, "referenceCode")));
        }
        catch (JsonException)
        {
            return (WebhookReading.Malformed, null);
        }
    }

    internal static IncomingTransfer? ReadApiRow(JsonElement row, string accountNumber)
    {
        string id = Text(row, "id");
        if (id.Length == 0 || Text(row, "transfer_type") != "in") return null;
        if (!IsMine(accountNumber, Text(row, "account_number"), Text(row, "va"))) return null;
        if (!TryAmount(row, "amount_in", out long amount) || !TryTime(Text(row, "transaction_date"), out var time)) return null;
        return new IncomingTransfer(
            $"v2:{id}", PaymentEventSource.Reconciliation, Text(row, "bank_brand_name"), time, amount,
            Text(row, "code"), Text(row, "transaction_content"), Text(row, "reference_number"));
    }

    private static bool IsMine(string mine, params string[] candidates) =>
        mine.Trim() is { Length: > 0 } account && candidates.Any(c => string.Equals(c.Trim(), account, StringComparison.OrdinalIgnoreCase));

    private static bool TryAmount(JsonElement root, string name, out long amount) =>
        long.TryParse(Text(root, name), NumberStyles.None, CultureInfo.InvariantCulture, out amount) && amount > 0;

    private static bool TryTime(string value, out DateTime utc)
    {
        bool ok = DateTime.TryParseExact(value, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local);
        utc = ok ? PaymentRules.FromVietnamTime(local) : default;
        return ok;
    }

    private static string Text(JsonElement root, string name) =>
        root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.String or JsonValueKind.Number
            ? value.ToString().Trim()
            : "";
}

public interface ISepayClient
{
    bool IsConfigured { get; }

    /// <summary>Tiền vào từ mốc cho trước. Ném HttpRequestException khi SePay không trả lời được.</summary>
    Task<IReadOnlyList<IncomingTransfer>> GetIncomingAsync(DateTime sinceUtc, string? contentContains, CancellationToken ct);
}

/// <summary>API giao dịch v2 của SePay, giới hạn 3 yêu cầu mỗi giây.</summary>
public sealed class SepayClient : ISepayClient
{
    private const int PageSize = 100, MaxPages = 10;
    private static readonly TimeSpan Pace = TimeSpan.FromMilliseconds(400);

    private readonly HttpClient _http;
    private readonly PaymentOptions _options;
    private readonly ILogger<SepayClient> _logger;

    public SepayClient(HttpClient http, IOptions<PaymentOptions> options, ILogger<SepayClient> logger)
    {
        _http = http;
        _options = options.Value;
        _logger = logger;
        _http.Timeout = TimeSpan.FromSeconds(20);
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_options.Sepay.ApiToken) && !string.IsNullOrWhiteSpace(_options.AccountNumber);

    public async Task<IReadOnlyList<IncomingTransfer>> GetIncomingAsync(DateTime sinceUtc, string? contentContains, CancellationToken ct)
    {
        if (!IsConfigured) return [];
        var found = new List<IncomingTransfer>();
        string since = PaymentRules.ToVietnamTime(sinceUtc).ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
        string query = $"transfer_type=in&transaction_date_sort=asc&per_page={PageSize}&transaction_date_from={Uri.EscapeDataString(since)}";
        if (contentContains is not null) query += $"&transaction_content={Uri.EscapeDataString(contentContains)}";

        for (int page = 1; page <= MaxPages; page++)
        {
            if (page > 1) await Task.Delay(Pace, ct);
            using var request = new HttpRequestMessage(HttpMethod.Get, $"{_options.Sepay.ApiUrl.TrimEnd('/')}/transactions?{query}&page={page}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _options.Sepay.ApiToken.Trim());
            using var response = await _http.SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
            {
                _logger.LogWarning("SePay từ chối yêu cầu đối soát: HTTP {Status}.", (int)response.StatusCode);
                throw new HttpRequestException("SePay không trả lời được yêu cầu đối soát.", null, response.StatusCode);
            }

            using var json = JsonDocument.Parse(await response.Content.ReadAsStreamAsync(ct));
            if (!json.RootElement.TryGetProperty("data", out var rows) || rows.ValueKind != JsonValueKind.Array)
            {
                throw new HttpRequestException("SePay trả về dữ liệu không đúng dạng.");
            }

            found.AddRange(rows.EnumerateArray().Select(r => SepayPayload.ReadApiRow(r, _options.AccountNumber)).OfType<IncomingTransfer>());
            bool more = json.RootElement.TryGetProperty("meta", out var meta) && meta.TryGetProperty("pagination", out var pages)
                && pages.TryGetProperty("has_more", out var hasMore) && hasMore.ValueKind == JsonValueKind.True;
            if (!more) return found;
        }

        _logger.LogWarning("Đối soát dừng ở {Pages} trang, có thể còn giao dịch chưa xem.", MaxPages);
        return found;
    }
}
