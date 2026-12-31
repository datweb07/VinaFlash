using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace VinaFlash.Application.Diagnostics;

/// <summary>
/// Gửi lỗi chưa bắt về Sentry. Chỉ gửi loại lỗi, câu lỗi đã lọc và tên hàm; không gửi tài khoản,
/// địa chỉ mạng, nội dung học hay thông tin nạp tiền. Không có DSN thì không làm gì.
/// </summary>
public sealed partial class ErrorReporter
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private readonly Uri? _endpoint;
    private readonly string _key = "";
    private readonly string _dsn;
    private readonly string _release;
    private readonly string _environment;
    private readonly string _platform;

    public ErrorReporter(string? dsn, string release, string environment, string platform)
    {
        _dsn = dsn?.Trim() ?? "";
        (_release, _environment, _platform) = (release, environment, platform);

        // DSN có dạng https://<khóa công khai>@<máy chủ>/<mã dự án>
        if (!Uri.TryCreate(_dsn, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback || uri.UserInfo.Length == 0) return;
        _key = uri.UserInfo.Split(':')[0];
        _endpoint = new Uri($"{uri.Scheme}://{uri.Authority}/api/{uri.AbsolutePath.Trim('/')}/envelope/");
    }

    public bool IsConfigured => _endpoint is not null;

    public string Describe(Exception error, string where)
    {
        string id = Guid.NewGuid().ToString("N");
        var frames = new StackTrace(error, false).GetFrames()
            .Select(f => f.GetMethod())
            .Where(m => m is not null)
            .Take(50)
            .Reverse()
            .Select(m => new { function = m!.Name, module = m.DeclaringType?.FullName, in_app = m.DeclaringType?.FullName?.StartsWith("VinaFlash", StringComparison.Ordinal) == true });

        string header = JsonSerializer.Serialize(new { event_id = id, sent_at = DateTime.UtcNow, dsn = _dsn });
        string body = JsonSerializer.Serialize(new
        {
            event_id = id,
            timestamp = DateTime.UtcNow,
            platform = "csharp",
            level = "error",
            release = _release,
            environment = _environment,
            tags = new { where = Clean(where), app = _platform },
            exception = new { values = new[] { new { type = error.GetType().FullName, value = Clean(error.Message), stacktrace = new { frames } } } }
        });
        return $"{header}\n{{\"type\":\"event\"}}\n{body}\n";
    }

    public async Task<bool> SendAsync(string envelope, CancellationToken ct = default)
    {
        if (_endpoint is null) return false;
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Post, _endpoint) { Content = new StringContent(envelope, Encoding.UTF8, "application/x-sentry-envelope") };
            request.Headers.TryAddWithoutValidation("X-Sentry-Auth", $"Sentry sentry_version=7, sentry_client=vinaflash/1.0, sentry_key={_key}");
            using var response = await Http.SendAsync(request, ct);
            return response.IsSuccessStatusCode;
        }
        catch (Exception)
        {
            return false; // Báo lỗi mà lỗi thì thôi, không được làm hỏng việc chính
        }
    }

    public static string Clean(string text)
    {
        text = QuotedText().Replace(text, "'…'");
        text = FilePath().Replace(text, "[tệp]"); // đường dẫn có tên người dùng Windows
        text = Email().Replace(text, "[email]");
        text = LongSecret().Replace(text, "[ẩn]");
        text = Digits().Replace(text, "[số]");
        return text.Length > 300 ? text[..300] : text;
    }

    [GeneratedRegex("""(["'“‘]).*?["'”’]""", RegexOptions.Singleline)]
    private static partial Regex QuotedText();

    [GeneratedRegex(@"(?<![A-Za-z])[A-Za-z]:\\[^\r\n:*?""<>|]+|/(?:data|home|Users|storage)/[^\r\n:*?""<>|]+")]
    private static partial Regex FilePath();

    [GeneratedRegex(@"[^\s@]+@[^\s@]+")]
    private static partial Regex Email();

    [GeneratedRegex(@"[A-Za-z0-9_\-\.\+/=]{24,}")]
    private static partial Regex LongSecret();

    [GeneratedRegex(@"\d{6,}")]
    private static partial Regex Digits();
}
