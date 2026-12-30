using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace VinaFlash.Application.Compliance;

/// <summary>
/// Quy tắc tuân thủ quyền riêng tư (Nghị định bảo vệ dữ liệu cá nhân VN),
/// bảo vệ người dưới 16 tuổi và bộ lọc tên hiển thị/username tiếng Việt + tiếng Anh chống giả mạo Admin.
/// </summary>
public static partial class PrivacyAndModerationPolicy
{
    public const string CurrentPolicyVersion = "2026.2-VN-PDPD";

    /// <summary>Đổi lời xin đồng ý AI thì đổi số này: ai đã đồng ý bản cũ sẽ được hỏi lại.</summary>
    public const string AiConsentVersion = "2026.2-google";
    public const int DefaultDeletionGraceDays = 14;
    public const int MinimumSocialAge = 16;
    public const string RequiredDeletionConfirmPhrase = "XOA TAI KHOAN";
    public const string MonetizationStatusNote = "Có bán kim cương, và có thể bán gói Pro, Max theo thời hạn, trả một lần, không tự gia hạn. Không quảng cáo, không bán điểm hay thứ hạng ở giải đấu.";

    private static readonly string[] ProfanityTokens =
    [
        // Tiếng Việt (đã bỏ dấu)
        "dit", "dm", "dcm", "vcl", "vkl", "lon", "cac", "buoi", "cho de", "ngu si", "mat day", "khon nan", "suc vat",
        // Tiếng Anh
        "fuck", "shit", "bitch", "asshole", "bastard", "dick", "pussy", "slut", "whore", "nigger", "faggot", "porn", "nude"
    ];

    private static readonly string[] AdminImpersonationTokens =
    [
        "admin", "administrator", "moderator", "supermod", "staff", "support",
        "vinaflash", "official", "system", "sysadmin", "root",
        "quantri", "quan tri", "hotro", "ho tro", "cskh", "banquantri", "bqt"
    ];

    /// <summary>
    /// Đánh giá tài khoản dưới 16 tuổi (nếu chưa cung cấp năm sinh: không chặn học nhưng chưa bật xã hội mặc định riêng tư).
    /// </summary>
    public static bool EvaluateIsUnder16(int? birthYear, DateOnly today)
    {
        if (!birthYear.HasValue)
        {
            return false;
        }

        if (birthYear.Value < 1900 || birthYear.Value > today.Year)
        {
            return true;
        }

        return (today.Year - birthYear.Value) < MinimumSocialAge;
    }

    /// <summary>
    /// Kiểm duyệt tên hiển thị và username: chống từ cấm tiếng Việt/Anh, chống lách luật bằng leetspeak và chống giả mạo Admin/Hệ thống.
    /// </summary>
    public static DisplayNameValidationResult ValidateDisplayNameOrUsername(string? rawInput, bool isUsername)
    {
        var trimmed = (rawInput ?? string.Empty).Trim();
        int minLen = isUsername ? 3 : 2;
        int maxLen = isUsername ? 24 : 40;

        if (trimmed.Length < minLen || trimmed.Length > maxLen)
        {
            return new DisplayNameValidationResult(
                false,
                "INVALID_LENGTH",
                isUsername
                    ? $"Tên người dùng phải dài từ {minLen} đến {maxLen} ký tự."
                    : $"Tên hiển thị phải dài từ {minLen} đến {maxLen} ký tự.");
        }

        if (isUsername && !UsernameCharsRegex().IsMatch(trimmed))
        {
            return new DisplayNameValidationResult(
                false,
                "INVALID_USERNAME_FORMAT",
                "Tên người dùng chỉ được chứa chữ thường, số và dấu gạch dưới (_), bắt đầu bằng chữ cái.");
        }

        string normalized = NormalizeForModeration(trimmed);
        string compact = normalized.Replace(" ", string.Empty).Replace("_", string.Empty);

        // 1. Chống giả mạo Admin / CSKH / Hệ thống VinaFlash
        foreach (var token in AdminImpersonationTokens)
        {
            var compactToken = token.Replace(" ", string.Empty);
            if (compact.Contains(compactToken, StringComparison.Ordinal))
            {
                return new DisplayNameValidationResult(
                    false,
                    "IMPERSONATION_BLOCKED",
                    "Tên này chứa từ khóa dành riêng cho quản trị viên/hệ thống VinaFlash.");
            }
        }

        // 2. Chặn từ ngữ thô tục tiếng Việt & tiếng Anh (so khớp theo ranh giới từ hoặc chuỗi rõ ràng)
        var words = normalized.Split([' ', '_', '-', '.'], StringSplitOptions.RemoveEmptyEntries);
        foreach (var bad in ProfanityTokens)
        {
            if (bad.Contains(' '))
            {
                if (normalized.Contains(bad, StringComparison.Ordinal))
                {
                    return new DisplayNameValidationResult(
                        false,
                        "PROFANITY_BLOCKED",
                        "Tên chứa từ ngữ không phù hợp với cộng đồng học tập.");
                }
            }
            else if (words.Any(w => w == bad) || (bad.Length >= 4 && compact.Contains(bad, StringComparison.Ordinal)))
            {
                return new DisplayNameValidationResult(
                    false,
                    "PROFANITY_BLOCKED",
                    "Tên chứa từ ngữ không phù hợp với cộng đồng học tập.");
            }
        }

        return new DisplayNameValidationResult(true);
    }

    public static string NormalizeForModeration(string input)
    {
        // Chuẩn hóa tiếng Việt không dấu + đổi chữ thường + quy đổi leetspeak phổ biến
        var formD = input.ToLowerInvariant()
            .Replace('đ', 'd')
            .Normalize(NormalizationForm.FormD);

        var sb = new StringBuilder(formD.Length);
        foreach (char c in formD)
        {
            var cat = CharUnicodeInfo.GetUnicodeCategory(c);
            if (cat == UnicodeCategory.NonSpacingMark) continue;

            char mapped = c switch
            {
                '@' or '4' => 'a',
                '0' => 'o',
                '1' or '!' or '|' => 'i',
                '3' => 'e',
                '$' or '5' => 's',
                '7' => 't',
                _ => c
            };
            sb.Append(mapped);
        }

        return MultiSpaceRegex().Replace(sb.ToString(), " ").Trim();
    }

    public static PrivacyPolicyDocumentDto GetPolicyDocument() =>
        new(
            Version: CurrentPolicyVersion,
            EffectiveDate: "2026-12-30",
            MonetizationNote: MonetizationStatusNote,
            Sections:
            [
                new(
                    "1. Dữ liệu cá nhân chúng tôi thu thập",
                    "VinaFlash chỉ thu thập thông tin tối thiểu để phục vụ việc học: email đăng nhập, tên hiển thị, tiến độ học tập, điểm XP, lịch sử ôn thẻ, phần bạn tự ghi khi học (dạy Nghé, việc sắp tới, sổ làm được), điều Bông nhớ về bạn và cài đặt ứng dụng. Khi bạn đăng nhập bằng Google, chúng tôi nhận email, tên và mã tài khoản Google, không nhận mật khẩu Google. Mọi dữ liệu nhạy cảm như mật khẩu đều được băm an toàn và không bao giờ ghi nhật ký."),
                new(
                    "2. Quyền đồng ý rõ ràng (Micro, AI Gia sư, Phân tích)",
                    "Bạn có toàn quyền bật/tắt sự đồng ý đối với micro luyện nói, AI Gia sư (mặc định TẮT) và phân tích cải thiện trải nghiệm. Khi bạn đồng ý dùng AI, câu bạn viết hoặc nói thành chữ được gửi tới Google để soạn câu trả lời, kèm trình độ, bài đang học, vài từ bạn sắp quên và những điều Bông nhớ về bạn, không kèm tên hay email. VinaFlash dùng gói miễn phí của Google: Google có thể dùng nội dung đó để cải thiện sản phẩm và có thể có người đọc. Vì vậy đừng kể chuyện riêng. Bạn xem, xóa hoặc tắt trí nhớ của Bông được bất cứ lúc nào. VinaFlash chỉ gửi chữ, không gửi âm thanh; trên Android, việc nhận giọng nói do dịch vụ của máy xử lý và có thể đi qua mạng của họ. Khi bạn đồng ý phân tích, VinaFlash đếm số lần bạn mở và làm xong từng phần học mới, không kèm nội dung. VinaFlash không nhận bản ghi âm của bạn. Bản thu trong Hộp giọng nói chỉ nằm trên máy của bạn, bạn xóa được bất cứ lúc nào."),
                new(
                    "3. Bảo vệ người học dưới 16 tuổi",
                    "Tài khoản xác nhận dưới 16 tuổi vẫn học đầy đủ bài học và flashcard, nhưng hệ thống tự động đặt hồ sơ ở chế độ Riêng tư và tắt các tính năng xã hội (bạn bè, bảng tin, quà tặng) và AI để đảm bảo an toàn. Theo quy định của Google, các tính năng AI chỉ dành cho người đã khai năm sinh và đủ 18 tuổi."),
                new(
                    "4. Quyền xuất dữ liệu và Xóa/Ẩn danh tài khoản",
                    $"Bạn có thể xuất bản sao dữ liệu cá nhân bất cứ lúc nào. Khi gửi yêu cầu xóa tài khoản, bạn có {DefaultDeletionGraceDays} ngày để hủy nếu đổi ý; sau thời hạn này toàn bộ dữ liệu định danh (email, tên, thiết bị, hoạt động xã hội) sẽ được xóa hoặc ẩn danh vĩnh viễn."),
                new(
                    "5. Kiếm tiền & Mua hàng trong ứng dụng",
                    MonetizationStatusNote)
            ]);

    [GeneratedRegex(@"^[a-z][a-z0-9_]{2,23}$", RegexOptions.Compiled)]
    private static partial Regex UsernameCharsRegex();

    [GeneratedRegex(@"\s+", RegexOptions.Compiled)]
    private static partial Regex MultiSpaceRegex();
}
