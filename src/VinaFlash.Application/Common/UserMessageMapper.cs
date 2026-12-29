using System.Diagnostics;
using System.Text.RegularExpressions;

namespace VinaFlash.Application.Common;

/// <summary>
/// Cửa duy nhất đổi lỗi thành câu cho người dùng. Chi tiết kỹ thuật chỉ vào nhật ký, không bao giờ lên giao diện.
/// </summary>
public static partial class UserMessageMapper
{
    public const string Offline = "Không có kết nối mạng. Kiểm tra rồi thử lại nhé.";
    public const string Trouble = "Có chút trục trặc. Bạn thử lại sau ít phút nhé.";
    public const string SignInAgain = "Bạn đăng nhập lại để tiếp tục nhé.";
    public const string SignIn = "Bạn đăng nhập để dùng phần này nhé.";
    public const string TooMany = "Bạn thử hơi nhiều lần. Đợi ít phút rồi thử lại.";

    /// <summary>
    /// Mã kỹ thuật được thay bằng câu soạn sẵn. Mã nghiệp vụ giữ câu của nơi trả lỗi (cụ thể hơn),
    /// với điều kiện câu đó viết cho người đọc; nếu không thì dùng <paramref name="fallback"/>.
    /// </summary>
    public static string For(string? code, string? message, string? fallback = null) => code switch
    {
        "NETWORK_ERROR" => Offline,
        "NOT_AUTHENTICATED" => SignIn,
        "SESSION_EXPIRED" or "INVALID_REFRESH_TOKEN" or "REFRESH_TOKEN_EXPIRED" or "INVALID_TOKEN" => SignInAgain,
        "HTTP_429" => TooMany,
        "HTTP_401" when !IsReadable(message) => SignInAgain,
        "EMPTY_RESPONSE" or "IDEMPOTENCY_CONFLICT" or "MISSING_IDEMPOTENCY_KEY" or "INVALID_IDEMPOTENCY_KEY" => Trouble,
        // Tính năng đang tạm dừng: máy chủ nói rõ vì sao
        "HTTP_503" when IsReadable(message) => message!,
        _ when code?.StartsWith("HTTP_5", StringComparison.Ordinal) == true => Trouble,
        _ => IsReadable(message) ? message! : fallback ?? Trouble
    };

    public static string UserMessage<T>(this Result<T> result, string fallback) =>
        For(result.ErrorCode, result.ErrorMessage, fallback);

    /// <summary>Ghi ngoại lệ vào nhật ký và trả về câu cho người dùng.</summary>
    public static string FromException(Exception exception, string fallback)
    {
        Trace.WriteLine(exception);
        return exception is HttpRequestException or TaskCanceledException or TimeoutException ? Offline : fallback;
    }

    /// <summary>Câu tiếng Việt, ngắn vừa phải và không lẫn thuật ngữ kỹ thuật.</summary>
    public static bool IsReadable(string? message) =>
        !string.IsNullOrWhiteSpace(message)
        && message.Length <= 240
        && message.Any(c => c > 127)
        && !TechnicalRegex().IsMatch(message);

    [GeneratedRegex(@"https?://|\b(HTTP|JSON|SQL|token|exception|null|payload|server|ID)\b|máy chủ|Exception", RegexOptions.IgnoreCase)]
    private static partial Regex TechnicalRegex();
}
