using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using VinaFlash.Domain.Entities;
using VinaFlash.Domain.Enums;

namespace VinaFlash.Application.Payments;

/// <summary>
/// Luật của đơn nạp.
/// <code>
/// Pending ──► Paid ──► Refunded
///    ├──► Expired ───┐
///    ├──► Cancelled ─┼─► Paid (tiền tới muộn nhưng đúng mã và đủ)
///    ├──► Underpaid ─┘   (chuyển thêm cho đủ, hoặc hoàn tiền)
///    └──► NeedsReview ──► Paid / Refunded / Cancelled (quản trị viên quyết định)
/// </code>
/// Mọi đường khác bị chặn.
/// </summary>
public static partial class PaymentRules
{
    public const int MaxPendingOrders = 3;
    public const string CodePrefix = "VF";
    public const int CodeSuffixLength = 10;

    /// <summary>Bỏ I, O, 0, 1 vì dễ đọc nhầm khi phải gõ tay. 32 ký tự mũ 10 là khoảng 10^15 khả năng.</summary>
    private const string CodeAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    public static readonly TimeSpan OrderLifetime = TimeSpan.FromMinutes(15);
    public static readonly TimeSpan WebhookTolerance = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    private static readonly Dictionary<PaymentOrderStatus, PaymentOrderStatus[]> Moves = new()
    {
        [PaymentOrderStatus.Pending] = [PaymentOrderStatus.Paid, PaymentOrderStatus.Expired, PaymentOrderStatus.Cancelled, PaymentOrderStatus.Underpaid, PaymentOrderStatus.NeedsReview],
        [PaymentOrderStatus.Expired] = [PaymentOrderStatus.Paid, PaymentOrderStatus.Underpaid, PaymentOrderStatus.NeedsReview],
        [PaymentOrderStatus.Cancelled] = [PaymentOrderStatus.Paid, PaymentOrderStatus.Underpaid, PaymentOrderStatus.NeedsReview],
        [PaymentOrderStatus.Underpaid] = [PaymentOrderStatus.Paid, PaymentOrderStatus.NeedsReview, PaymentOrderStatus.Refunded],
        [PaymentOrderStatus.NeedsReview] = [PaymentOrderStatus.Paid, PaymentOrderStatus.Refunded, PaymentOrderStatus.Cancelled],
        [PaymentOrderStatus.Paid] = [PaymentOrderStatus.Refunded],
        [PaymentOrderStatus.Refunded] = []
    };

    public static bool CanMove(PaymentOrderStatus from, PaymentOrderStatus to) => Moves[from].Contains(to);

    public static void Move(PaymentOrder order, PaymentOrderStatus to, DateTime utcNow)
    {
        if (!CanMove(order.Status, to))
        {
            throw new InvalidOperationException($"Đơn nạp không được chuyển từ {order.Status} sang {to}.");
        }

        order.Status = to;
        order.MarkUpdated(utcNow);
    }

    public static string NewCode() => CodePrefix + RandomNumberGenerator.GetString(CodeAlphabet, CodeSuffixLength);

    /// <summary>
    /// Mọi chuỗi trong nội dung chuyển khoản có hình dạng mã đơn. Ngân hàng hay dán thêm chữ sát hai bên nên quét cả chuỗi chồng nhau;
    /// chuỗi nào không có đơn thật thì bên gọi tự loại, không đoán.
    /// </summary>
    public static IReadOnlyList<string> FindCodes(params string?[] texts) => texts
        .Where(t => !string.IsNullOrWhiteSpace(t))
        .SelectMany(t => CodePattern().Matches(t!.ToUpperInvariant()).Select(m => m.Groups[1].Value))
        .Distinct()
        .Take(20)
        .ToList();

    [GeneratedRegex("(?=(VF[A-HJ-NP-Z2-9]{10}))")]
    private static partial Regex CodePattern();

    /// <summary>
    /// Webhook và API giao dịch đặt mã khác nhau cho cùng một khoản tiền, nên nhận ra nhau bằng chính khoản tiền đó.
    /// </summary>
    public static string Fingerprint(string? reference, long amountVnd, DateTime transferredAtUtc, string? content)
    {
        var local = transferredAtUtc + VietnamOffset;
        string raw = string.IsNullOrWhiteSpace(reference)
            ? $"t|{local:yyyyMMddHHmmss}|{amountVnd}|{string.Concat((content ?? "").Where(char.IsLetterOrDigit)).ToUpperInvariant()}"
            : $"r|{local:yyyyMMdd}|{amountVnd}|{reference.Trim().ToUpperInvariant()}";
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }

    /// <summary>SePay gửi giờ Việt Nam không kèm múi giờ.</summary>
    public static DateTime FromVietnamTime(DateTime local) => DateTime.SpecifyKind(local - VietnamOffset, DateTimeKind.Utc);

    public static DateTime ToVietnamTime(DateTime utc) => DateTime.SpecifyKind(utc + VietnamOffset, DateTimeKind.Unspecified);

    /// <summary>SePay ký chuỗi "thời điểm.thân yêu cầu" bằng HMAC-SHA256. Thiếu bất cứ thứ gì cũng là không hợp lệ.</summary>
    public static bool IsSignatureValid(byte[] rawBody, string? timestamp, string? signature, string? secret, DateTime utcNow)
    {
        if (string.IsNullOrWhiteSpace(secret) || string.IsNullOrWhiteSpace(signature)) return false;
        if (!long.TryParse(timestamp, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out long seconds)) return false;
        double age = (utcNow - DateTime.UnixEpoch).TotalSeconds - seconds;
        if (Math.Abs(age) > WebhookTolerance.TotalSeconds) return false;

        return CryptographicOperations.FixedTimeEquals(
            Encoding.ASCII.GetBytes(Sign(rawBody, seconds, secret)),
            Encoding.ASCII.GetBytes(signature.Trim().ToLowerInvariant()));
    }

    public static string Sign(byte[] rawBody, long timestamp, string secret)
    {
        byte[] signed = [.. Encoding.ASCII.GetBytes($"{timestamp}."), .. rawBody];
        return "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), signed));
    }
}
